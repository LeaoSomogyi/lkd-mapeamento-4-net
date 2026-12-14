# lkd-mapeamento-4-net — Mapeamento de objetos no ASP.NET Core 10 (Mapperly)

[![CI](https://github.com/LeaoSomogyi/lkd-mapeamento-4-net/actions/workflows/ci.yml/badge.svg)](https://github.com/LeaoSomogyi/lkd-mapeamento-4-net/actions/workflows/ci.yml)

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![C# 14](https://img.shields.io/badge/C%23-14-239120?logo=csharp&logoColor=white)
![ASP.NET Core 10](https://img.shields.io/badge/ASP.NET%20Core-10%20MVC%20%2B%20Controllers-512BD4)
![Mapperly 4.3](https://img.shields.io/badge/Mapperly-4.3.1-0A7BBB)
![MongoDB 8](https://img.shields.io/badge/MongoDB-8-47A248?logo=mongodb&logoColor=white)
![k6](https://img.shields.io/badge/k6-load%20test-7D64FF?logo=k6&logoColor=white)
![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)

Este repositório faz parte da série **"ASP.NET Core vs Spring Boot"** que publico no LinkedIn. A ideia **não** é eleger
um vencedor, e sim mostrar os pontos fortes de cada stack implementando **exatamente o mesmo contrato HTTP e o mesmo
comportamento** dos dois lados. Este é o **post #4: mapeamento de objetos**.

Até o post #3, entidade ⇄ DTO era mapeado **à mão** (`ProductMappings.cs`). Aqui a mão sai e entra um **gerador de código
em tempo de compilação**: o [**Mapperly**](https://mapperly.riok.app), um *source generator* do Roslyn. Você escreve a
**assinatura** (`partial`) e as exceções à convenção (atributos); o compilador escreve o corpo. Nada de reflection em
runtime, o código gerado é C# comum (dá para ler e depurar) e **mapeamento quebrado vira erro de compilação**. No Java,
o irmão é o **MapStruct** (annotation processor do `javac`): mesma filosofia, estilos diferentes. E o elefante na sala
do .NET, o **AutoMapper**, tem uma [seção só para ele](#11-e-o-automapper).

- Este repo (.NET 10): <https://github.com/LeaoSomogyi/lkd-mapeamento-4-net>
- Repo irmão (Java 25 / Spring Boot 4.2 / MapStruct 1.6): <https://github.com/LeaoSomogyi/lkd-mapeamento-4-java>
- Repo central da série: <https://github.com/LeaoSomogyi/lkd-java-vs-net-posts>

---

## Sumário

1. [O que este repo demonstra](#1-o-que-este-repo-demonstra)
2. [Arquitetura](#2-arquitetura)
3. [Como rodar](#3-como-rodar)
4. [Tour pelo código](#4-tour-pelo-código)
5. [Regra por regra](#5-regra-por-regra)
6. [O código gerado](#6-o-código-gerado)
7. [Quebre o build de propósito](#7-quebre-o-build-de-propósito)
8. [Pegadinhas](#8-pegadinhas)
9. [Lado a lado com o Spring Boot](#9-lado-a-lado-com-o-spring-boot)
10. [O que o .NET não tem pronto (e tudo bem)](#10-o-que-o-net-não-tem-pronto-e-tudo-bem)
11. [E o AutoMapper?](#11-e-o-automapper)
12. [Testes](#12-testes)
13. [Performance (k6)](#13-performance-k6)
14. [Estrutura de pastas](#14-estrutura-de-pastas)
15. [Licença](#15-licença)

---

## 1. O que este repo demonstra

Cinco peças, cada uma com um endpoint (ou teste) que deixa o comportamento do mapper **visível**:

1. **Mapeamento rico sem banco** — `GET /api/mapping/showcase`: renomear (`name` → `title`), **achatar** objeto
   aninhado (`supplier.name` → `supplierName`, **por convenção**, sem configurar), enum → enum com nomes diferentes,
   data → texto com formato explícito, lista aninhada com renomeação, campo calculado e campo de origem ignorado.
2. **"Shapes" escolhidos em runtime** — `GET /api/products/{id}?shape=detail|card|label`: a forma da resposta é decidida
   pela query string. No Spring isso é o `ConversionService`, pronto; aqui é um **registry de ~40 linhas, à mão**
   (`IObjectMapper` + `MapperRegistry`).
3. **Projeção no banco a partir do mapper** — `GET /api/products/cards`: o Mapperly gera um
   `IQueryable<ProductCard> ProjectToCard(this IQueryable<Product>)` e o LINQ do driver do Mongo traduz para
   **`$project`**: só `_id`, `name` e `price` saem do banco. **Pronto aqui**, à mão no Spring.
4. **Atualização parcial** — `PATCH /api/products/{id}`: um mapper `void` aplica o patch **sobre** a entidade existente
   e **ignora `null`** (`AllowNullPropertyAssignment = false`).
5. **Erro de mapeamento é erro de compilação** — `RequiredMappingStrategy.Target` + `RMG012` como **erro** no
   `.editorconfig`: propriedade no DTO sem origem = **build quebrado** (passo a passo na seção 7).

Além disso (herdado dos posts anteriores): CRUD com **MVC + Repository** sobre o MongoDB (documento **idêntico** ao do
Spring Data), **ProblemDetails (RFC 9457)** com `correlationId` em toda resposta de erro, API key nas operações de
escrita (agora também no `PATCH`), **Swagger/OpenAPI** nativo, **Central Package Management**, testes com
`WebApplicationFactory<Program>` e k6.

## 2. Arquitetura

### Camadas

```mermaid
flowchart LR
    Client([Cliente HTTP])

    subgraph Pipeline["Pipeline ASP.NET Core"]
        direction LR
        EH[ExceptionHandler<br/>GlobalExceptionHandler]
        CID[CorrelationIdMiddleware]
        MVC[MVC<br/>ModelStateInvalidFilter · ApiKeyFilter]
    end

    subgraph App["Aplicação"]
        PC[ProductsController]
        MC[MappingController]
        PS[ProductService]
        CS[CatalogService<br/>dados fixos]
        IR[(IProductRepository)]
        MR[MongoProductRepository]
    end

    subgraph Mapping["Mapping/ (gerado no build)"]
        PM[ProductMapper<br/>ToResponse · ToCard · ToLabel<br/>ProjectToCard · ToEntity]
        PPM[ProductPatchMapper<br/>ApplyPatch]
        CEM[CatalogEntryMapper<br/>ToView]
        OM[IObjectMapper<br/>MapperRegistry — à mão]
    end

    DB[(MongoDB<br/>lkd.products)]

    Client --> EH --> CID --> MVC --> PC & MC
    PC --> PS --> IR --> MR --> DB
    PC -. "?shape=" .-> OM -.-> PM
    PS -.-> PM & PPM
    MR -. ProjectToCard .-> PM
    MC --> CS -.-> CEM
```

### Quando o mapper nasce

O mapper não existe no seu código-fonte, nem é montado no startup: ele é **escrito pelo compilador**. Mesma ideia nas
duas stacks, em momentos e formatos parecidos:

```mermaid
flowchart LR
    subgraph NET[".NET (este repo)"]
        direction LR
        A1["ProductMapper.cs<br/>static partial class + [Mapper]<br/>métodos partial + atributos"] --> A2["Roslyn (dotnet build)<br/>+ source generator do Mapperly"]
        A2 --> A3["ProductMapper.g.cs<br/>(em memória; em disco com<br/>EmitCompilerGeneratedFiles)"]
        A3 --> A4["método ESTÁTICO no<br/>Lkd.Mapeamento.Api.dll"]
        A4 --> A5["chamada direta:<br/>product.ToResponse()"]
    end

    subgraph JAVA["Java (repo irmão)"]
        direction LR
        B1["ProductMapper.java<br/>interface + @Mapper"] --> B2["javac (mvn compile)<br/>+ annotation processor do MapStruct"]
        B2 --> B3["ProductMapperImpl.java<br/>(target/generated-sources/annotations)"]
        B3 --> B4["@Component no .jar"]
        B4 --> B5["bean do Spring,<br/>injetado no construtor"]
    end
```

Nos dois casos o mapper é gerado **dentro do Dockerfile** também: o `dotnet publish` roda o source generator (e o
`mvn package` roda o annotation processor). Diagnóstico do gerador = erro no `docker build`.

### `GET /api/products/cards`: onde a projeção acontece

```mermaid
sequenceDiagram
    autonumber
    participant C as Cliente
    participant PC as ProductsController
    participant PS as ProductService
    participant R as MongoProductRepository
    participant G as ProductMapper.ProjectToCard<br/>(gerado)
    participant D as LINQ do driver (LINQ3)
    participant M as MongoDB

    C->>PC: GET /api/products/cards?limit=50
    PC->>PS: GetCardsAsync(50)
    PS->>R: GetCardsAsync(clamp(50) = 50)
    R->>G: collection.AsQueryable().OrderBy(Id).Take(50).ProjectToCard()
    G-->>R: IQueryable (Queryable.Select com new ProductCard { Id, Title = x.Name, Price })
    R->>D: MongoQueryable.ToListAsync(query)
    D->>M: aggregate [ $sort {_id:1}, $limit 50, $project {_id, Title:"$name", Price:"$price"} ]
    M-->>D: só _id, name→Title, price (sku, stock e createdAt nem saem do banco)
    D-->>R: List<ProductCard>
    R-->>C: 200 [{"id","title","price"}, ...]
```

No Java, o passo 4 não existe: o MapStruct só mapeia objetos em memória. O repo irmão escreve a lista de campos à mão
(`Query.fields().include("name").include("price")`) e trava essa lista com um teste contra o `ProductCardMapper`.

## 3. Como rodar

**Pré-requisito: só Docker** (com Docker Compose v2). Não precisa ter o .NET SDK instalado para subir a aplicação.

```bash
docker compose up --build
```

- API: <http://localhost:8082>
- **Swagger UI: <http://localhost:8082/swagger>** (documento OpenAPI em <http://localhost:8082/openapi/v1.json>)
- MongoDB: `localhost:27017` (se a porta estiver ocupada, por exemplo pelo compose do repo Java, use
  `MONGO_PORT=27018 docker compose up --build`)
- API key padrão: `lkd-demo-key` (troque com `API_KEY=minha-chave docker compose up --build`)

> Sem Docker, com o .NET 10 SDK e um Mongo local: `dotnet run --project src/Lkd.Mapeamento.Api`
> (sobe em <http://localhost:8082> pelo `launchSettings.json`).

### Testando pelo Swagger

1. Abra <http://localhost:8082/swagger> e clique em **Authorize**.
2. Informe `lkd-demo-key` (header `X-Api-Key`), confirme em **Authorize** e feche a janela.
3. Em **POST /api/products**, clique em **Try it out** → **Execute**: o corpo de exemplo já vem preenchido (`201`).
   Depois, copie o `id` e teste o **GET** com `shape=card`/`label` e o **PATCH** (o exemplo muda só o `price`).

### Exemplos com `curl`

```bash
BASE=http://localhost:8082
KEY=lkd-demo-key
CT='Content-Type: application/json'

curl -s $BASE/health
# {"status":"UP","stack":"aspnetcore-10"}

# --- Peça 1: o showcase (sem banco, determinístico) ------------------------------------------
curl -s $BASE/api/mapping/showcase | jq .
# {
#   "id": "665f1c2e8a1b2c3d4e5f6a7b",
#   "title": "Teclado mecânico",            <- name, renomeado
#   "sku": "KB-001",
#   "price": 199.90,                         <- escala preservada
#   "availability": "LOW_STOCK",             <- StockStatus.Low -> Availability.LowStock
#   "releaseDate": "2026-12-15",             <- DateOnly -> string com formato explícito
#   "supplierName": "ACME Periféricos Ltda", <- supplier.name, achatado por convenção
#   "supplierCountry": "BR",
#   "totalStock": 7,                         <- calculado: 5 + 2
#   "variants": [ { "color": "preto", "stock": 5 }, { "color": "branco", "stock": 2 } ]
# }                                          (internalCode não sai)

# --- CRUD -----------------------------------------------------------------------------------
curl -s -i -X POST $BASE/api/products -H "$CT" -d '{"name":"Teclado","sku":"KB-001","price":199.90,"stock":10}'
# 401 "Missing X-Api-Key header."

curl -s -X POST $BASE/api/products -H "$CT" -H "X-Api-Key: $KEY" -d '{"name":"","sku":"","price":0,"stock":-1}'
# 400 "One or more validation errors occurred." com "errors": {"name":[...],"sku":[...],"price":[...],"stock":[...]}

ID=$(curl -s -X POST $BASE/api/products -H "$CT" -H "X-Api-Key: $KEY" \
  -d '{"name":"Teclado","sku":"KB-001","price":199.90,"stock":10}' | jq -r .id)
# 201 {"id":"...","name":"Teclado","sku":"KB-001","price":199.90,"stock":10,"createdAt":"...Z"}

# --- Peça 2: shapes -------------------------------------------------------------------------
curl -s "$BASE/api/products/$ID"               # detail (padrão): as 6 chaves
curl -s "$BASE/api/products/$ID?shape=detail"  # idem, mas passando pelo IObjectMapper
curl -s "$BASE/api/products/$ID?shape=card"
# {"id":"...","title":"Teclado","price":199.90}
curl -s "$BASE/api/products/$ID?shape=label"
# {"sku":"KB-001","text":"KB-001 | Teclado | 199.90"}
curl -s "$BASE/api/products/$ID?shape=xml"
# 400 {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"Unknown shape","status":400,
#      "detail":"Shape 'xml' is not supported. Use one of: card, detail, label.","instance":"/api/products/...",
#      "allowed":["card","detail","label"],"correlationId":"...", ...}

# --- Peça 3: projeção no banco --------------------------------------------------------------
curl -s "$BASE/api/products/cards?limit=10"
# [{"id":"...","title":"Teclado","price":199.90}]

# --- Peça 4: PATCH --------------------------------------------------------------------------
curl -s -X PATCH "$BASE/api/products/$ID" -H "$CT" -H "X-Api-Key: $KEY" -d '{"price":149.90}'
# 200: só o price mudou
curl -s -X PATCH "$BASE/api/products/$ID" -H "$CT" -H "X-Api-Key: $KEY" -d '{"name":null,"stock":3}'
# 200: name continua "Teclado" (null = não mexa), stock 3
curl -s -X PATCH "$BASE/api/products/$ID" -H "$CT" -H "X-Api-Key: $KEY" -d '{"name":"   ","stock":-1}'
# 400 com errors.name ("name must not be blank") e errors.stock, e NADA sobre price/sku (não vieram)
curl -s -i -X PATCH "$BASE/api/products/$ID" -H "$CT" -d '{"price":149.90}'
# 401 "Missing X-Api-Key header."

curl -s -i -X DELETE "$BASE/api/products/$ID" -H "X-Api-Key: $KEY"
# 204
```

O [`scripts/smoke.sh`](scripts/smoke.sh) faz tudo isso (e confere cada resposta) — é o mesmo arquivo, byte a byte,
do repo Java: `BASE_URL=http://localhost:8082 ./scripts/smoke.sh`.

## 4. Tour pelo código

| Peça | Arquivo | O que faz |
|---|---|---|
| 1 | [`Mapping/CatalogEntryMapper.cs`](src/Lkd.Mapeamento.Api/Mapping/CatalogEntryMapper.cs) | Todas as regras do showcase em atributos (`[MapProperty]`, `[MapEnumValue]`, `StringFormat`, `Use`) |
| 1 | [`Catalog/`](src/Lkd.Mapeamento.Api/Catalog) · [`Dtos/CatalogEntryView.cs`](src/Lkd.Mapeamento.Api/Dtos/CatalogEntryView.cs) | Modelo rico (records) e o DTO de saída |
| 1 | [`Services/CatalogService.cs`](src/Lkd.Mapeamento.Api/Services/CatalogService.cs) · [`Controllers/MappingController.cs`](src/Lkd.Mapeamento.Api/Controllers/MappingController.cs) | Dados fixos + `GET /api/mapping/showcase` |
| 2 | [`Mapping/IObjectMapper.cs`](src/Lkd.Mapeamento.Api/Mapping/IObjectMapper.cs) · [`Mapping/MapperRegistry.cs`](src/Lkd.Mapeamento.Api/Mapping/MapperRegistry.cs) | O "conversion service" à mão: `FrozenDictionary<(Type, Type), Func<object, object>>` |
| 2 | [`Configuration/MappingConfiguration.cs`](src/Lkd.Mapeamento.Api/Configuration/MappingConfiguration.cs) | `AddLkdMapping()`: registra os 3 shapes com os métodos gerados |
| 2 | [`Controllers/ProductsController.cs`](src/Lkd.Mapeamento.Api/Controllers/ProductsController.cs) | Dicionário de shapes, 400 "Unknown shape" (antes do 404) e `objectMapper.Map(product, shapeType)` |
| 2/3 | [`Mapping/ProductMapper.cs`](src/Lkd.Mapeamento.Api/Mapping/ProductMapper.cs) | `ToResponse`, `ToCard`, `ToLabel` (`[MapPropertyFromSource]`), `ProjectToCard` (IQueryable) e `ToEntity` |
| 3 | [`Repositories/MongoProductRepository.cs`](src/Lkd.Mapeamento.Api/Repositories/MongoProductRepository.cs) | `CardsQuery` (`OrderBy` + `Take` + `ProjectToCard`) e `MongoQueryable.ToListAsync` |
| 4 | [`Mapping/ProductPatchMapper.cs`](src/Lkd.Mapeamento.Api/Mapping/ProductPatchMapper.cs) | `[Mapper(AllowNullPropertyAssignment = false)]` + `void ApplyPatch(patch, product)` |
| 4 | [`Dtos/ProductPatch.cs`](src/Lkd.Mapeamento.Api/Dtos/ProductPatch.cs) · [`Dtos/NotBlankIfPresentAttribute.cs`](src/Lkd.Mapeamento.Api/Dtos/NotBlankIfPresentAttribute.cs) | Corpo do PATCH e o "não pode ser em branco SE veio" |
| 5 | [`.editorconfig`](.editorconfig) | `dotnet_diagnostic.RMG012.severity = error` (e RMG037/RMG038) |
| 5 | [`Lkd.Mapeamento.Api.csproj`](src/Lkd.Mapeamento.Api/Lkd.Mapeamento.Api.csproj) | `EmitCompilerGeneratedFiles` e o Mapperly com `ExcludeAssets="runtime"` |
| — | [`Services/ProductService.cs`](src/Lkd.Mapeamento.Api/Services/ProductService.cs) | CRUD + PATCH, só chamando mappers gerados |
| — | [`Configuration/JsonConfiguration.cs`](src/Lkd.Mapeamento.Api/Configuration/JsonConfiguration.cs) | O mínimo do STJ: acentos sem escape e enum como `LOW_STOCK` |

## 5. Regra por regra

O showcase inteiro em [`CatalogEntryMapper.cs`](src/Lkd.Mapeamento.Api/Mapping/CatalogEntryMapper.cs). A coluna do
MapStruct é a do [repo irmão](https://github.com/LeaoSomogyi/lkd-mapeamento-4-java).

| Regra | Mapperly (este repo) | MapStruct (Java) |
|---|---|---|
| mesmo nome (`id`, `sku`, `price`) | automático | automático |
| renomear `name` → `title` | `[MapProperty(nameof(CatalogEntry.Name), nameof(CatalogEntryView.Title))]` | `@Mapping(target = "title", source = "name")` |
| achatar `supplier.name` → `supplierName` (e `country`) | **automático por convenção** (`SupplierName` = `Supplier` + `Name`): nenhuma linha | explícito: `@Mapping(target = "supplierName", source = "supplier.name")` (e o `country`) |
| enum → enum com nomes diferentes | método `ToAvailability` com `[MapEnumValue(StockStatus.Low, Availability.LowStock)]` (×3) + `[MapProperty(nameof(CatalogEntry.Status), nameof(CatalogEntryView.Availability))]` | `@ValueMapping(source = "LOW", target = "LOW_STOCK")` (×3) + `@Mapping(target = "availability", source = "status")` |
| data → texto com formato explícito | `[MapProperty(..., StringFormat = "yyyy-MM-dd")]` | `@Mapping(target = "releaseDate", dateFormat = "yyyy-MM-dd")` |
| lista aninhada com renomeação | `ToVariantView(Variant)` com `[MapProperty(nameof(Variant.ColorName), nameof(VariantView.Color))]`, usado para cada item | `VariantView toView(Variant v)` com `@Mapping(target = "color", source = "colorName")` |
| campo calculado (`totalStock`) | `[MapProperty(nameof(CatalogEntry.Variants), nameof(CatalogEntryView.TotalStock), Use = nameof(SumStock))]` + `private static int SumStock(IReadOnlyList<Variant> v)` | `@Mapping(target = "totalStock", source = "variants", qualifiedByName = "sumStock")` + `@Named("sumStock")` |
| campo de origem ignorado (`internalCode`) | nada (`RequiredMappingStrategy.Target` só cobra o destino) | nada (`unmappedTargetPolicy` só olha o destino) |

O mapper completo, do jeito que está no arquivo:

```csharp
[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, EnumMappingStrategy = EnumMappingStrategy.ByName)]
public static partial class CatalogEntryMapper
{
    [MapProperty(nameof(CatalogEntry.Name), nameof(CatalogEntryView.Title))]
    [MapProperty(nameof(CatalogEntry.Status), nameof(CatalogEntryView.Availability))]
    [MapProperty(nameof(CatalogEntry.ReleaseDate), nameof(CatalogEntryView.ReleaseDate), StringFormat = "yyyy-MM-dd")]
    [MapProperty(nameof(CatalogEntry.Variants), nameof(CatalogEntryView.TotalStock), Use = nameof(SumStock))]
    public static partial CatalogEntryView ToView(CatalogEntry entry);

    [MapProperty(nameof(Variant.ColorName), nameof(VariantView.Color))]
    private static partial VariantView ToVariantView(Variant variant);

    [MapEnumValue(StockStatus.Available, Availability.InStock)]
    [MapEnumValue(StockStatus.Low, Availability.LowStock)]
    [MapEnumValue(StockStatus.SoldOut, Availability.OutOfStock)]
    private static partial Availability ToAvailability(StockStatus status);

    private static int SumStock(IReadOnlyList<Variant> variants) => variants.Sum(variant => variant.Stock);
}
```

Três observações que viram conteúdo:

- **`nameof` em vez de string.** `[MapProperty("Name", "Title")]` também funciona, mas com `nameof` um rename no
  domínio quebra o build no lugar certo. No MapStruct os nomes são strings (`"supplier.name"`), validadas pelo
  processor.
- **O achatamento por convenção é o ponto mais "mágico" do Mapperly** (e o mais explícito do MapStruct). As duas
  escolhas são defensáveis: menos linhas aqui, menos surpresa lá. Com `RequiredMappingStrategy.Target`, se a convenção
  não achar a origem, o build quebra, então a mágica tem rede de segurança.
- **`Use = nameof(SumStock)` é o `qualifiedByName` do Mapperly**: os tipos do método precisam bater **exatamente**
  com os da origem (`IReadOnlyList<Variant>`) e do destino (`int`).

## 6. O código gerado

O Mapperly gera C# **comum**. Para ver no disco, o `.csproj` da API liga:

```xml
<EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
```

e, depois de um `dotnet build`, os arquivos ficam em
`src/Lkd.Mapeamento.Api/obj/<Configuration>/net10.0/generated/Riok.Mapperly/Riok.Mapperly.MapperGenerator/`
(`ProductMapper.g.cs`, `ProductPatchMapper.g.cs`, `CatalogEntryMapper.g.cs`). No Visual Studio/Rider, "Go to
Implementation" no método `partial` leva direto para lá. O job `build-test` do CI imprime um trecho deles.

O `ApplyPatch` (peça 4) _(conferir no CI: formato esperado a partir dos testes de snapshot do Mapperly 4.3)_:

```csharp
// <auto-generated />
#nullable enable
namespace Lkd.Mapeamento.Api.Mapping
{
    public static partial class ProductPatchMapper
    {
        [global::System.CodeDom.Compiler.GeneratedCode("Riok.Mapperly", "4.3.1.0")]
        public static partial void ApplyPatch(global::Lkd.Mapeamento.Api.Dtos.ProductPatch patch, global::Lkd.Mapeamento.Api.Domain.Product product)
        {
            if (patch.Name != null)
            {
                product.Name = patch.Name;
            }
            if (patch.Sku != null)
            {
                product.Sku = patch.Sku;
            }
            if (patch.Price != null)
            {
                product.Price = patch.Price.Value;
            }
            if (patch.Stock != null)
            {
                product.Stock = patch.Stock.Value;
            }
        }
    }
}
```

Repare: `decimal?` → `decimal` vira `if (patch.Price != null) product.Price = patch.Price.Value;`, e não um
`?? default` que zeraria o preço. `Id` e `CreatedAt` nem aparecem (`[MapperIgnoreTarget]`).

E a projeção da peça 3 _(conferir no CI)_: um `Queryable.Select` com uma **árvore de expressão** (não um delegate),
que é o que o driver do Mongo consegue traduzir:

```csharp
public static partial global::System.Linq.IQueryable<global::Lkd.Mapeamento.Api.Dtos.ProductCard> ProjectToCard(
    this global::System.Linq.IQueryable<global::Lkd.Mapeamento.Api.Domain.Product> query)
{
#nullable disable
    return global::System.Linq.Queryable.Select(
        query,
        x => new global::Lkd.Mapeamento.Api.Dtos.ProductCard()
        {
            Id = x.Id!,          // ObjectIdOf(...) INLINADO pelo Mapperly
            Title = x.Name,      // a regra do ToCard
            Price = x.Price,
        }
    );
#nullable enable
}
```

A consulta que o driver monta com isso (o `ToString()` do `IQueryable`, sem conectar no banco; teste
`CardsTests.Generated_projection_becomes_a_project_stage_in_mongo`) _(conferir no CI)_:

```text
lkd.products.Aggregate([{ "$sort" : { "_id" : 1 } }, { "$limit" : 10 },
  { "$project" : { "_id" : "$_id", "Title" : "$name", "Price" : "$price" } }])
```

> O nome do campo de **saída** do `$project` é o da propriedade C# (`Title`), porque o driver monta um class map
> para o `ProductCard` só para ler o resultado de volta. O JSON da API continua `title` (camelCase do STJ).

## 7. Quebre o build de propósito

O objetivo da peça 5: **esquecer de mapear um campo não pode compilar**. Faça o teste:

1. Em [`Dtos/CatalogEntryView.cs`](src/Lkd.Mapeamento.Api/Dtos/CatalogEntryView.cs), adicione uma propriedade que o
   `CatalogEntry` não tem:

   ```csharp
   public sealed record CatalogEntryView(
       string Id,
       // ... (igual)
       IReadOnlyList<VariantView> Variants)
   {
       public string Color { get; init; } = "";
   }
   ```

2. Rode `dotnet build`. Resultado esperado _(conferir no CI: texto exato do compilador)_:

   ```text
   src/Lkd.Mapeamento.Api/Mapping/CatalogEntryMapper.cs(33,5): error RMG012: The member Color on the mapping target
   type Lkd.Mapeamento.Api.Dtos.CatalogEntryView was not found on the mapping source type
   Lkd.Mapeamento.Api.Catalog.CatalogEntry [.../src/Lkd.Mapeamento.Api/Lkd.Mapeamento.Api.csproj]

   Build FAILED.
   ```

3. Agora apague a linha `dotnet_diagnostic.RMG012.severity = error` do [`.editorconfig`](.editorconfig) e rode de novo:
   **compila**, com `warning RMG012`, e o `color` sai `""` em produção. É por isso que a linha existe:
   **os diagnósticos do Mapperly são warnings por padrão** e a série não liga `TreatWarningsAsErrors`.

Duas variações que mostram o resto do quadro:

- **Parâmetro novo no record posicional** (`..., IReadOnlyList<VariantView> Variants, string Color)`): o Mapperly não acha
  construtor com todos os argumentos mapeáveis → `error RMG013: Lkd.Mapeamento.Api.Dtos.CatalogEntryView has no accessible
  constructor with mappable arguments` _(conferir)_. Esse já é **erro por padrão**, com ou sem `.editorconfig`.
- **Propriedade `required` nova** (ex.: no `ProductCard`): `error RMG023: Required member ... was not found on the mapping
  source type ...` _(conferir)_, também erro por padrão.

No Java, o mesmo experimento (`String color` no record `CatalogEntryView`) dá
`error: Unmapped target property: "color".` _(conferir no repo irmão)_ graças ao `unmappedTargetPolicy = ReportingPolicy.ERROR`.

## 8. Pegadinhas

### 1. `DateOnly` → `string` sem `StringFormat` depende da cultura

Sem o `StringFormat`, o Mapperly gera `source.ReleaseDate.ToString()`: em pt-BR, `15/12/2026`; na cultura invariante
(a do container, com `InvariantGlobalization`), `12/15/2026`. Com `StringFormat = "yyyy-MM-dd"` sai `2026-12-15` em
qualquer cultura (teste `Release_date_format_does_not_depend_on_the_current_culture`, que roda em pt-BR). Para controlar
também o calendário, o Mapperly tem `[FormatProvider]` (um `IFormatProvider` do mapper, ex.: `CultureInfo.InvariantCulture`).

### 2. `[RegularExpression]` aceita `""`

O `RegularExpressionAttribute` só aplica a regex em string **não vazia**: `{"name":""}` passaria. O `[Required]` também
não serve (rejeita o `null`, que no PATCH quer dizer "não mexa"). Solução: um atributo de 10 linhas,
[`[NotBlankIfPresent]`](src/Lkd.Mapeamento.Api/Dtos/NotBlankIfPresentAttribute.cs). Os dois comportamentos têm teste.

### 3. `AllowNullPropertyAssignment` é do mapper inteiro

Na 4.3 ele só existe no `[Mapper]` (não há atributo por método). Ligar no `ProductMapper` mudaria o POST/PUT também,
por isso o PATCH tem um mapper só dele ([`ProductPatchMapper`](src/Lkd.Mapeamento.Api/Mapping/ProductPatchMapper.cs)).
E uma honestidade: como as propriedades do `Product` **não são anuláveis**, o Mapperly já pularia o `null` com a
configuração padrão (`ThrowOnPropertyMappingNullMismatch = false` = "null para destino não anulável: ignora"). O flag
deixa a intenção explícita e protege o dia em que o produto ganhar uma propriedade anulável.

### 4. Projeção: `required`/`init` em vez de record posicional, e cuidado com `?? ""`

- O `ProductCard` tem `required ... { get; init; }`: o Mapperly gera `new ProductCard { ... }` (um `MemberInit`), que o
  LINQ do driver traduz sem precisar casar parâmetro de construtor com propriedade.
- `Product.Id` é `string?` e `ProductCard.Id` é `string`. Por padrão o Mapperly resolve isso com `x.Id ?? ""`. Em
  memória, ótimo; dentro do `IQueryable`, vira um `$ifNull` entre o `_id` (serializado como **ObjectId**) e a string
  `""`, e o driver recusa ("argument serializers are not compatible"). A saída foi um método **inlinável**,
  `ObjectIdOf(string? id) => id!`, usado só nesse campo (`[UserMapping(Default = false)]` + `Use = nameof(ObjectIdOf)`):
  na projeção ele vira só `x.Id`.
- A regra `Name → Title` fica no `ToCard`; o `ProjectToCard` não tem atributo nenhum. O Mapperly usa a configuração
  do mapeamento `Product → ProductCard` do mesmo mapper ao montar o `Select`. Uma regra, dois usos.

### 5. `ToListAsync` ambíguo no .NET 10

O `System.Linq.AsyncEnumerable` (novo no .NET 10) e o driver do Mongo têm `ToListAsync`. Lição do post #1: chamar a
versão do driver na forma estática, `MongoQueryable.ToListAsync(query, ct)`. (`IAsyncCursorSourceExtensions.ToListAsync`
não serve aqui: o tipo estático depois do `Select` é `IQueryable<ProductCard>`, não `IAsyncCursorSource<T>`.)

### 6. Diagnósticos do Mapperly são warnings por padrão

Sem o `.editorconfig`, destino sem origem compila e sai com o valor default (seção 7). E o `.editorconfig` precisa ir
para **dentro** do build do Docker (`COPY .editorconfig ...` no Dockerfile), senão a imagem compila com a regra
mais frouxa que o `dotnet build` local.

### 7. Mapper estático não vai para o container

O Mapperly não gera registro em DI (nem precisa: não há estado). Quem vai para o container é o `IObjectMapper` à mão
(singleton). E o pacote entra com `ExcludeAssets="runtime" PrivateAssets="all"`: os atributos têm `[Conditional]` e
somem do IL, então o assembly da API **nem referencia** o Mapperly (teste `Mapperly_is_not_a_runtime_dependency`).

### 8. `?shape=` vazio vira `null` no model binding

O MVC converte string vazia da query em `null` (`ConvertEmptyStringToNull`), e o vazio cairia no padrão `detail`. O
contrato diz que vazio é **400**, então o controller confere `Request.Query.ContainsKey("shape")`.

### 9. Acentos e enum no JSON (lição do post #3)

Sem o encoder, `mecânico` sai `mecânico`; sem o `JsonStringEnumConverter(SnakeCaseUpper)`, `availability` sai `1`.
É tudo o que sobrou do post #3 em [`JsonConfiguration.cs`](src/Lkd.Mapeamento.Api/Configuration/JsonConfiguration.cs).

### 10. Lições dos posts #1 a #3 já aplicadas

`OpenApiSecuritySchemeReference` com `context.Document` (senão `"security": [{}]`), números sem `["integer","string"]`,
`[ProducesResponseType]` 201/204, só `application/json`, `Examples` em vez de `Example`, modelos em `Microsoft.OpenApi`
(2.x), `ValidateOnBuild`. A diferença intencional continua: POST/PATCH **sem chave** e com **corpo inválido** dá **400**
aqui e **401** no Spring (o `ModelStateInvalidFilter` roda antes do filtro da API key).

## 9. Lado a lado com o Spring Boot

| Conceito | Mapperly (.NET) | MapStruct (Java) |
|---|---|---|
| Declarar o mapper | `[Mapper] static partial class` | `@Mapper interface` |
| Configuração compartilhada | propriedades do `[Mapper]` (ou `[MapperDefaults]` no assembly) | `@MapperConfig` + `@Mapper(config = ...)` |
| Renomear | `[MapProperty(nameof(A.X), nameof(B.Y))]` | `@Mapping(source = "x", target = "y")` |
| Achatar | automático por convenção (`SupplierName`) ou `[MapProperty("Supplier.Name", ...)]` | `@Mapping(source = "supplier.name", ...)` |
| Ignorar destino | `[MapperIgnoreTarget(nameof(B.Id))]` | `@Mapping(target = "id", ignore = true)` |
| Enum → enum | `[MapEnumValue(A.X, B.Y)]` | `@ValueMapping(source = "X", target = "Y")` |
| Formato de data/número | `StringFormat = "yyyy-MM-dd"` | `dateFormat = "yyyy-MM-dd"` / `numberFormat` |
| Método próprio para um campo | `Use = nameof(Metodo)` | `qualifiedByName` + `@Named` |
| Campo a partir do objeto inteiro | `[MapPropertyFromSource(nameof(B.Text), Use = ...)]` | `@Mapping(target = "text", expression = "java(...)")` |
| Atualizar objeto existente | método `void` com o destino como 2º parâmetro (ou `[MappingTarget]`) | `@MappingTarget` |
| Ignorar `null` no update | `AllowNullPropertyAssignment = false` | `NullValuePropertyMappingStrategy.IGNORE` |
| Destino sem origem = erro | `RequiredMappingStrategy.Target` + `RMG012` como erro no `.editorconfig` | `unmappedTargetPolicy = ReportingPolicy.ERROR` |
| Integração com o framework | classe estática (ou `AddSingleton` à mão se quiser injetar) | `componentModel = "spring"` (vira `@Component`) |
| Herança/polimorfismo | `[MapDerivedType]` | `@SubclassMapping` |
| Antes/depois do mapeamento | não tem: um método seu que chama o gerado | `@BeforeMapping` / `@AfterMapping` |
| Conversão escolhida em runtime | **à mão** (`IObjectMapper`/`MapperRegistry`) | `ConversionService` (pronto) |
| Projeção para consulta | **`IQueryable<T>` gerado** (vira `$project`/SQL) | não tem (lista de campos à mão) |
| Onde ver o gerado | `obj/.../generated/Riok.Mapperly/` (`EmitCompilerGeneratedFiles`) | `target/generated-sources/annotations/` |
| Mapper "por reflection" | AutoMapper | ModelMapper |

## 10. O que o .NET não tem pronto (e tudo bem)

**Conversão genérica "objeto → tipo escolhido em runtime".** No Spring, o `ConversionService` é do próprio framework:
cada mapper MapStruct estende `Converter<Product, X>`, vira bean e o Spring Boot o registra sozinho no
`mvcConversionService`; o controller chama `conversionService.convert(product, shapeType)`. No ASP.NET Core não existe
um conversor genérico (o `IMapper.Map<T>(object)` que muita gente conhece é do AutoMapper). Aqui são ~40 linhas:

```csharp
// Configuration/MappingConfiguration.cs
var registry = MapperRegistry.CreateBuilder()
    .Register<Product, ProductResponse>(ProductMapper.ToResponse)
    .Register<Product, ProductCard>(ProductMapper.ToCard)
    .Register<Product, ProductLabel>(ProductMapper.ToLabel)
    .Build();                                  // FrozenDictionary<(Type, Type), Func<object, object>>
services.AddSingleton<IObjectMapper>(registry);

// Controllers/ProductsController.cs
return Ok(objectMapper.Map(product, shapeType));
```

Em troca: a lista é explícita (um par novo = uma linha), sem conversões "de brinde" (o `ConversionService` tem
centenas, inclusive o `ObjectToObjectConverter`, que converte sozinho por reflection se o DTO tiver um `from(Product)`,
uma pegadinha que o repo Java documenta) e sem reflection na chamada. Um teste garante que todo shape do controller
está registrado.

> E o contrário: o **MapStruct não gera projeção**. O repo Java escreve `Query.fields().include("name").include("price")`
> à mão, alinhado com o `ProductCardMapper`, e um teste trava os dois juntos (a projeção por DTO do Spring Data casa por
> **nome** de propriedade e não sabe que `title` vem de `name`). Aqui é o `ProjectToCard` gerado. Veja "O que o Spring
> não tem pronto (e tudo bem)" no [repo irmão](https://github.com/LeaoSomogyi/lkd-mapeamento-4-java).

## 11. E o AutoMapper?

O **AutoMapper** (Jimmy Bogard, hoje mantido pela LuckyPennySoftware) foi por mais de uma década o mapper "padrão" do
.NET. Este repo não o usa, e o motivo não é técnico só. Fatos conferidos em 14/12/2026:

- **Licença.** Na **versão 15** (2025) o AutoMapper passou a ter **licença dupla**: uso comercial exige chave paga.
  A versão mais recente é a **17.0.0** (12/11/2026), que mira o .NET 11 e removeu o suporte a .NET 8 e 9
  ([releases](https://github.com/LuckyPennySoftware/AutoMapper/releases)).
- **A última versão MIT tem um CVE sem correção.** A **14.0.0** é afetada pelo
  [**CVE-2026-32933 / GHSA-rvv3-g6hj-g44x**](https://github.com/advisories/GHSA-rvv3-g6hj-g44x) (DoS por recursão sem
  limite, CVSS 7.5). As correções saíram só nas linhas comerciais (15.1.x e 16.1.1+; a 15.1.1 foi despublicada, use
  15.1.3+). A 16.3.0 e a 15.1.4 corrigiram mais dois DoS ligados ao `MaxDepth`.
- **Conceitualmente**, o AutoMapper é **convenção + reflection/expressões compiladas em runtime**: o mapa é montado
  no startup (`MapperConfiguration`) e um erro de configuração só aparece se você rodar
  `AssertConfigurationIsValid()` num teste, ou em produção. O Mapperly faz o mesmo trabalho (inclusive o
  `ProjectTo<T>` para `IQueryable`) em **tempo de compilação**, com o erro no build e o código gerado à vista.
- **No Java**, o equivalente do AutoMapper é o **ModelMapper** (reflection, Apache 2.0); o MapStruct é o equivalente do
  Mapperly. Citados, não usados.

Nada disso é crítica ao mantenedor: cobrar pelo trabalho é direito dele, e muita base de código continua bem servida
pagando a licença. O post só mostra que existe uma alternativa MIT, gerada em compile-time, que cobre o caso comum.
Se você tem AutoMapper hoje, o caminho de migração costuma ser: um `[Mapper]` por perfil, `ProjectTo<T>()` vira um
método `IQueryable` gerado, e o `AssertConfigurationIsValid()` vira o `.editorconfig` com `RMG012 = error`.

## 12. Testes

Pré-requisito: .NET 10 SDK.

```bash
dotnet test
```

Os testes ficam em [`tests/Lkd.Mapeamento.Tests`](tests/Lkd.Mapeamento.Tests) e sobem a API **inteira** com
`WebApplicationFactory<Program>` (o `Program.cs` real, com `ValidateOnBuild` ligado). O que encosta no Mongo sai do
container e entra um repository em memória, cujo `GetCardsAsync` usa o **mesmo** `CardsQuery`/`ProjectToCard` gerado
sobre uma lista (`AsQueryable()`): o Select gerado roda em LINQ-to-Objects igualzinho. Nenhum Mongo é necessário. Cobrem:

- **Peça 1:** showcase igual ao contrato (`JsonNode.DeepEquals`) e os trechos crus; cada regra direto no mapper (achatar,
  enum ×3, total recalculado) e o `StringFormat` com `CultureInfo.CurrentCulture = pt-BR` (o `ToString()` puro daria
  `15/12/2026`);
- **Peça 2:** os 3 shapes, `detail` igual ao padrão, desconhecido (`xml`, `CARD`, vazio) → 400 com `allowed`, shape
  checado **antes** do 404, e o `MapperRegistry` unitário (par registrado, par **não** registrado →
  `InvalidOperationException`, `CanMap`, os 3 pares da aplicação);
- **Peça 3:** 3 chaves, ordem por id, `limit` (e `0`/negativo → 1), rota `cards` vs `{id}`, a **MQL** gerada
  (`$project` com `"$name"` e sem `sku`/`stock`/`createdAt`/`$ifNull`) e a mesma projeção em memória;
- **Peça 4:** só `price`, `null` ignorado, `{}`, persistido, validação só do que veio (as 4 mensagens), 404, 401, e
  unitários do `ApplyPatch` (`decimal?` nulo não zera o preço) e do `[NotBlankIfPresent]` (mais a prova de que o
  `[RegularExpression]` sozinho aceita `""`);
- **Peça 5:** os métodos são `static` e têm `[GeneratedCode("Riok.Mapperly")]`, os mappers são classes estáticas e o
  assembly **não referencia** o Mapperly. (O "build quebra" não cabe num teste: teste que não compila não roda. Fica
  no passo a passo da seção 7.)
- CRUD, API key, ProblemDetails com `correlationId`, escala do decimal, a factory subindo **sem `IMongoClient`** e
  Swagger/OpenAPI (inclusive o schema do `ProductCard` com `title` e o `PATCH` com segurança).

> O build da imagem Docker **não** roda os testes (mas roda o gerador). O CI roda `dotnet test` e depois sobe o compose
> e executa o [`scripts/smoke.sh`](scripts/smoke.sh) (idêntico ao do repo Java), que deixa um produto `KB-KEEP` gravado
> para o passo "Documento gravado no Mongo" mostrar o formato real.

## 13. Performance (k6)

O script [`perf/load.js`](perf/load.js) é **idêntico** nos repos Java e .NET (só muda o ambiente). O objetivo é medir o
**custo do mapeamento por requisição**, não fazer benchmark definitivo:

1. **setup**: espera o `/health` (que também informa a stack) e cria 50 produtos (com API key);
2. **cenário** `constant-vus`: 50 VUs por 30 s fazendo, a cada iteração:
   - `GET /api/products/{id}` (entidade → DTO, caminho tipado);
   - `GET /api/products/{id}?shape=label` (conversão escolhida em **runtime**: registry aqui, `ConversionService` lá);
   - `GET /api/products/cards?limit=50` (**projeção no banco**: `$project` gerado aqui, campos à mão lá);
   - `GET /api/mapping/showcase` (grafo rico **sem banco**);
   - `PATCH /api/products/{id}` (atualização parcial + `update` no Mongo);
3. **thresholds**: `p(95) < 250 ms` (`< 500 ms` em cards e PATCH) e menos de 1% de erros;
4. **handleSummary**: grava `perf/results/summary-aspnetcore-10.json`.

```bash
# com a API já de pé (docker compose up --build), em outro terminal:
docker compose --profile perf run --rm k6
```

Como ler: **p(50)** é a experiência típica; **p(95)/p(99)** mostram a cauda (GC, pool de threads, I/O). `showcase`
isola o mapper (sem banco); `shape-label` x `get-product` mostra o custo do "tipo escolhido em runtime" sobre o
caminho tipado; `cards` mostra o efeito de trazer só 3 campos do banco. Rode **duas vezes**: a primeira inclui warmup
(JIT, tiered compilation, pool de conexões). Entre rodadas, `docker compose down -v` (o `cards?limit=50` conta com o
banco só com os 50 produtos do setup). `cpus: "2"` e `mem_limit: 1g` são iguais nos dois composes. O `textSummary`
vem do jslib do k6, então o container precisa de internet.

### Resultados

_(preenchido após a validação local)_

## 14. Estrutura de pastas

```text
lkd-mapeamento-4-net/
├── Lkd.Mapeamento.sln
├── .editorconfig                  # RMG012 (destino sem origem) = ERRO  ← peça 5
├── Directory.Build.props          # TFM, nullable, implicit usings, metadados
├── Directory.Packages.props       # Central Package Management (Riok.Mapperly 4.3.1, MongoDB.Driver 3.14.1...)
├── Dockerfile                     # multi-stage: sdk:10.0 -> aspnet:10.0, usuário não-root (o mapper é gerado aqui)
├── docker-compose.yml             # mongo + app (+ k6 no profile "perf")
├── perf/
│   ├── load.js                    # k6 (idêntico ao do repo Java)
│   └── results/                   # summary-<stack>.json (gerado)
├── scripts/
│   └── smoke.sh                   # smoke test do contrato (idêntico ao do repo Java)
├── src/
│   └── Lkd.Mapeamento.Api/
│       ├── Program.cs             # AddLkdMapping() + pipeline
│       ├── Catalog/               # CatalogEntry, Supplier, Variant, StockStatus (domínio do showcase)
│       ├── Configuration/         # MappingConfiguration (peça 2), JsonConfiguration, Mongo, OpenAPI, AppOptions
│       ├── Controllers/           # Products (CRUD + shapes + cards + PATCH), Mapping (showcase), Health
│       ├── Domain/                # Product, ProductNotFoundException
│       ├── Dtos/                  # ProductResponse/Card/Label, CatalogEntryView, ProductPatch, [NotBlankIfPresent]...
│       ├── Mapping/               # mappers Mapperly + IObjectMapper/MapperRegistry (à mão)
│       ├── Repositories/          # IProductRepository (com GetCardsAsync) + Mongo (CardsQuery)
│       ├── Services/              # ProductService, CatalogService
│       └── Web/                   # ApiKeyFilter, CorrelationId, GlobalExceptionHandler, ProblemDetails
└── tests/
    └── Lkd.Mapeamento.Tests/
        ├── Infrastructure/        # ApiFactory, repository em memória (ProjectToCard em LINQ-to-Objects), helpers
        ├── ShowcaseTests.cs                               # peça 1
        ├── ShapeTests.cs, MapperRegistryTests.cs          # peça 2
        ├── CardsTests.cs                                  # peça 3 (inclusive a MQL)
        ├── PatchTests.cs                                  # peça 4
        ├── GeneratedCodeTests.cs                          # peça 5
        └── ProductsTests.cs, OpenApiTests.cs, MongoNotRequiredTests.cs
```

## 15. Licença

Distribuído sob a licença [MIT](LICENSE). © 2026 Leão Somogyi.
