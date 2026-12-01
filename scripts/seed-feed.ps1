<#
.SYNOPSIS
    Popula a API com dados de teste para o feed: 2 usuários, 4 pets, seguidores,
    e, a cada execução, uma rodada nova de posts, reações, comentários e respostas.

.DESCRIPTION
    Pode ser rodado quantas vezes quiser:
      - usuários, pets e "seguir" são criados só na primeira vez (depois são reaproveitados);
      - posts e interações são sempre novos, para o feed ganhar conteúdo a cada execução.

    Usuários de teste (login no Web com o e-mail e a senha abaixo):
      ana.teste@revolucaodospets.dev   (pets: Thor, cão / Mel, gata)
      bruno.teste@revolucaodospets.dev (pets: Luna, cã / Pipoca, gato)

    A API precisa estar com o código novo (endpoint de feed). Rode a API localmente
    (dotnet run em aRevolucaoDosPet) ou informe -ApiBaseUrl de um ambiente atualizado.
    Nunca rode contra produção: o script cria dados de verdade no Mongo.

.EXAMPLE
    .\scripts\seed-feed.ps1
.EXAMPLE
    .\scripts\seed-feed.ps1 -ApiBaseUrl http://localhost:5159 -Rounds 3
#>
[CmdletBinding()]
param(
    [string] $ApiBaseUrl = "http://localhost:5159",

    # Senha dos dois usuários de teste (mínimo 8 caracteres).
    [string] $Password = "PetsTeste#2026",

    # Quantas rodadas de posts e interações criar nesta execução.
    [ValidateRange(1, 20)]
    [int] $Rounds = 1
)

$ErrorActionPreference = "Stop"
$ApiBaseUrl = $ApiBaseUrl.TrimEnd("/")

# ---------------------------------------------------------------------------
# Dados de exemplo
# ---------------------------------------------------------------------------
$Users = @(
    @{ Key = "ana";   Name = "Ana Teste";   Email = "ana.teste@revolucaodospets.dev";   City = "Cuiabá";    State = "MT"
       Bio = "Tutora do Thor e da Mel. Conta de teste." }
    @{ Key = "bruno"; Name = "Bruno Teste"; Email = "bruno.teste@revolucaodospets.dev"; City = "São Paulo"; State = "SP"
       Bio = "Tutor da Luna e do Pipoca. Conta de teste." }
)

$Pets = @(
    @{ Owner = "ana";   Name = "Thor";   Username = "thor.teste";   Species = "DOG"; Sex = "MALE";   Breed = "Golden Retriever"; Bio = "Fã de bolinha e de banho de mangueira." }
    @{ Owner = "ana";   Name = "Mel";    Username = "mel.teste";    Species = "CAT"; Sex = "FEMALE"; Breed = "Siamês";           Bio = "Dorme 20 horas por dia e julga o resto." }
    @{ Owner = "bruno"; Name = "Luna";   Username = "luna.teste";   Species = "DOG"; Sex = "FEMALE"; Breed = "Border Collie";    Bio = "Mais inteligente que o tutor." }
    @{ Owner = "bruno"; Name = "Pipoca"; Username = "pipoca.teste"; Species = "CAT"; Sex = "MALE";   Breed = "SRD";              Bio = "Caçador oficial de tampinhas." }
)

$Captions = @(
    "Primeiro passeio da semana! ☀️",
    "Alguém aí também acorda o tutor às 5h? 😅",
    "Banho tomado, cheirosinho demais 🛁",
    "Olha essa carinha pedindo petisco...",
    "Domingo é dia de preguiça 😴",
    "Ganhei brinquedo novo e já destruí metade 🧸",
    "Pose de modelo pro ensaio de hoje 📸",
    "Quem resiste a esse olhar? 🥺",
    "Aniversário de adoção! Obrigado por tudo ❤️",
    "Explorando o parque novo do bairro 🌳"
)
$HashtagPool = @("adoteumpet", "vidadepet", "petsdobrasil", "amorpet", "domingo", "passeio", "fofura", "revolucaodospets")
$Comments    = @("Que lindo! 😍", "Morri de fofura", "Manda beijo pra ele!", "Precisamos marcar um passeio juntos 🐾",
                 "Hahaha a cara dele 😂", "Que foto incrível!", "Tô apaixonada", "Quero um igual!")
$Replies     = @("Obrigado! ❤️", "Vamos sim, bora marcar!", "Ele mandou lambeijos 😘", "Ela adorou o elogio!", "Hahaha ele é assim mesmo")
$CommentEmojis = @("❤️", "😂", "🐾", "😍", "👏")

# ---------------------------------------------------------------------------
# Cliente HTTP
# ---------------------------------------------------------------------------

# Chama a API e devolve @{ Status; Body }. Não lança exceção para 4xx, para o script decidir o que fazer.
function Invoke-Api {
    param(
        [Parameter(Mandatory)] [string] $Method,
        [Parameter(Mandatory)] [string] $Path,
        [object] $Body,
        [string] $Token
    )

    $headers = @{}
    if ($Token) { $headers["Authorization"] = "Bearer $Token" }

    $request = @{
        Method          = $Method
        Uri             = "$ApiBaseUrl/$($Path.TrimStart('/'))"
        Headers         = $headers
        UseBasicParsing = $true
    }
    if ($null -ne $Body) {
        $json = $Body | ConvertTo-Json -Depth 10 -Compress
        $request["Body"] = [System.Text.Encoding]::UTF8.GetBytes($json)
        $request["ContentType"] = "application/json; charset=utf-8"
    }

    try {
        $response = Invoke-WebRequest @request
        $content = $null
        if ($response.Content) {
            $text = $response.Content
            if ($text -is [byte[]]) { $text = [System.Text.Encoding]::UTF8.GetString($text) }
            $content = $text | ConvertFrom-Json
        }
        return @{ Status = [int]$response.StatusCode; Body = $content }
    }
    catch {
        $status = 0
        if ($_.Exception.Response) { $status = [int]$_.Exception.Response.StatusCode }
        if ($status -eq 0) {
            throw "Não foi possível falar com a API em $ApiBaseUrl. Ela está rodando? ($($_.Exception.Message))"
        }
        $message = $_.ErrorDetails.Message
        return @{ Status = $status; Body = $null; Error = $message }
    }
}

# Igual a Invoke-Api, mas interrompe o script se o status não for um dos esperados.
function Invoke-ApiExpect {
    param(
        [string] $Method, [string] $Path, [object] $Body, [string] $Token,
        [int[]] $Expected = @(200, 201, 204)
    )
    $result = Invoke-Api -Method $Method -Path $Path -Body $Body -Token $Token
    if ($Expected -notcontains $result.Status) {
        throw "$Method $Path devolveu $($result.Status): $($result.Error)"
    }
    return $result
}

function Write-Step([string] $Text) { Write-Host "`n== $Text" -ForegroundColor Cyan }
function Write-Done([string] $Text) { Write-Host "   ✓ $Text" -ForegroundColor Green }
function Write-Skip([string] $Text) { Write-Host "   · $Text" -ForegroundColor DarkGray }

function Get-RandomItem([object[]] $Items) { return $Items[(Get-Random -Maximum $Items.Count)] }

# ---------------------------------------------------------------------------
# Usuários e pets (criados só uma vez)
# ---------------------------------------------------------------------------
function Connect-TestUser($User) {
    $register = Invoke-Api -Method POST -Path "api/Users/register" -Body @{
        name = $User.Name; email = $User.Email; password = $Password
        bio = $User.Bio; city = $User.City; state = $User.State; country = "BR"
    }
    switch ($register.Status) {
        201     { Write-Done "Usuário $($User.Email) criado" }
        409     { Write-Skip "Usuário $($User.Email) já existe" }
        default { throw "Cadastro de $($User.Email) falhou ($($register.Status)): $($register.Error)" }
    }

    $login = Invoke-Api -Method POST -Path "api/Auth/login" -Body @{ username = $User.Email; password = $Password }
    if ($login.Status -ne 200) {
        throw "Login de $($User.Email) falhou ($($login.Status)). Se o usuário já existia com outra senha, rode com -Password <senha>."
    }
    return @{ Token = $login.Body.token; UserId = $login.Body.userId }
}

function Get-OrCreatePet($Pet, [string] $Token) {
    $search = Invoke-ApiExpect -Method GET -Path "api/Pets?Name=$([uri]::EscapeDataString($Pet.Name))&IncludeArchived=true" -Token $Token
    $existing = @($search.Body.items) | Where-Object { $_.name -eq $Pet.Name } | Select-Object -First 1
    if ($existing) {
        Write-Skip "Pet $($Pet.Name) já existe"
        return $existing
    }

    $body = @{
        name = $Pet.Name; username = $Pet.Username; species = $Pet.Species; sex = $Pet.Sex
        breed = $Pet.Breed; bio = $Pet.Bio; visibility = "PUBLIC"
        avatarUrl = (Get-PetPhotoUrl $Pet.Species)
    }
    $created = Invoke-Api -Method POST -Path "api/Pets" -Body $body -Token $Token
    if ($created.Status -eq 409) {
        # Username já usado por outra conta: cria sem username.
        $body.Remove("username")
        $created = Invoke-ApiExpect -Method POST -Path "api/Pets" -Body $body -Token $Token
    }
    elseif ($created.Status -ne 201) {
        throw "Criar o pet $($Pet.Name) falhou ($($created.Status)): $($created.Error)"
    }
    Write-Done "Pet $($Pet.Name) criado"
    return $created.Body
}

function Add-Follow([string] $PetId, [string] $PetName, [string] $Token, [string] $FollowerName) {
    $result = Invoke-Api -Method POST -Path "api/PetFollowers/$PetId/users" -Token $Token
    switch ($result.Status) {
        201     { Write-Done "$FollowerName agora segue $PetName" }
        409     { Write-Skip "$FollowerName já segue $PetName" }
        default { Write-Warning "Seguir $PetName falhou ($($result.Status)): $($result.Error)" }
    }
}

# ---------------------------------------------------------------------------
# Fotos: cães e gatos de APIs públicas; se falhar, imagem genérica.
# ---------------------------------------------------------------------------
function Get-PetPhotoUrl([string] $Species) {
    try {
        if ($Species -eq "DOG") {
            return (Invoke-RestMethod -Uri "https://dog.ceo/api/breeds/image/random" -TimeoutSec 8).message
        }
        if ($Species -eq "CAT") {
            return (Invoke-RestMethod -Uri "https://api.thecatapi.com/v1/images/search" -TimeoutSec 8)[0].url
        }
    }
    catch { }
    return "https://picsum.photos/seed/$([guid]::NewGuid().ToString('N'))/800/800"
}

# ---------------------------------------------------------------------------
# Uma rodada de conteúdo novo
# ---------------------------------------------------------------------------
function New-Post($Pet, $Session) {
    $tags = $HashtagPool | Get-Random -Count 2
    $visibility = Get-RandomItem @("PUBLIC", "PUBLIC", "PUBLIC", "FOLLOWERS_ONLY")
    $body = @{
        petId = $Pet.id; type = "PHOTO"; visibility = $visibility
        caption = Get-RandomItem $Captions
        hashtags = @($tags)
        media = @(@{ url = (Get-PetPhotoUrl $Pet.species); type = "image" })
    }
    $post = (Invoke-ApiExpect -Method POST -Path "api/Posts" -Body $body -Token $Session.Token).Body
    Write-Done "Post novo de $($Pet.name) ($visibility): `"$($post.caption)`""
    return $post
}

function Add-Interactions($Post, $Author, $Visitor, $VisitorPet) {
    # Reação do visitante: às vezes como usuário (LIKE/LOVE), às vezes em nome do pet dele (BARK/MEOW).
    if ((Get-Random -Maximum 2) -eq 0) {
        $reaction = @{ type = (Get-RandomItem @("LIKE", "LOVE")) }
    }
    else {
        $petReaction = "MEOW"
        if ($VisitorPet.species -eq "DOG") { $petReaction = "BARK" }
        $reaction = @{ type = $petReaction; petId = $VisitorPet.id }
    }
    $react = Invoke-Api -Method POST -Path "api/PostReactions/$($Post.id)" -Body $reaction -Token $Visitor.Token
    if ($react.Status -in 200, 201) { Write-Done "Reação $($reaction.type)" } else { Write-Warning "Reação falhou ($($react.Status)): $($react.Error)" }

    # O autor também curte o próprio post (conta no contador e aparece na lista de quem reagiu).
    Invoke-Api -Method POST -Path "api/PostReactions/$($Post.id)" -Body @{ type = "LOVE" } -Token $Author.Token | Out-Null

    # Comentário do visitante, resposta do autor e reação ao comentário.
    $comment = (Invoke-ApiExpect -Method POST -Path "api/Comments" -Token $Visitor.Token -Body @{
        postId = $Post.id; content = (Get-RandomItem $Comments)
    }).Body
    Write-Done "Comentário: `"$($comment.content)`""

    $reply = (Invoke-ApiExpect -Method POST -Path "api/Comments" -Token $Author.Token -Body @{
        postId = $Post.id; parentId = $comment.id; content = (Get-RandomItem $Replies)
    }).Body
    Write-Done "Resposta: `"$($reply.content)`""

    $emoji = Get-RandomItem $CommentEmojis
    Invoke-ApiExpect -Method POST -Path "api/Comments/$($comment.id)/reactions" -Body @{ emoji = $emoji } -Token $Author.Token | Out-Null
    Write-Done "Reação $emoji no comentário"
}

# ---------------------------------------------------------------------------
# Execução
# ---------------------------------------------------------------------------
Write-Host "API: $ApiBaseUrl" -ForegroundColor Yellow

Write-Step "Usuários"
$sessions = @{}
foreach ($user in $Users) { $sessions[$user.Key] = Connect-TestUser $user }

Write-Step "Pets"
$petsByOwner = @{ ana = @(); bruno = @() }
foreach ($pet in $Pets) {
    $petsByOwner[$pet.Owner] += Get-OrCreatePet $pet $sessions[$pet.Owner].Token
}

Write-Step "Seguidores"
foreach ($pet in $petsByOwner["bruno"]) { Add-Follow $pet.id $pet.name $sessions["ana"].Token "Ana" }
foreach ($pet in $petsByOwner["ana"])   { Add-Follow $pet.id $pet.name $sessions["bruno"].Token "Bruno" }

$createdPosts = @()
for ($round = 1; $round -le $Rounds; $round++) {
    Write-Step "Rodada ${round} de ${Rounds}: posts e interações novas"
    foreach ($authorKey in @("ana", "bruno")) {
        $visitorKey = "bruno"
        if ($authorKey -eq "bruno") { $visitorKey = "ana" }

        $pet = Get-RandomItem $petsByOwner[$authorKey]
        $post = New-Post $pet $sessions[$authorKey]
        Add-Interactions $post $sessions[$authorKey] $sessions[$visitorKey] (Get-RandomItem $petsByOwner[$visitorKey])
        $createdPosts += $post
    }
}

Write-Step "Pronto"
Write-Host "   $($createdPosts.Count) posts novos. Entre no Web com um dos usuários para ver o feed:"
foreach ($user in $Users) { Write-Host "     $($user.Email)" }
Write-Host "   Senha: a informada em -Password (padrão do script)."
Write-Host "   Posts criados agora:"
foreach ($post in $createdPosts) { Write-Host "     /post/$($post.id)" }
