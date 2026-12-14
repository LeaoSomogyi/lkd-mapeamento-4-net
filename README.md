# lkd-mapeamento-4-net — Mapeamento de objetos no ASP.NET Core 10 + Mapperly (com o AutoMapper na comparação)

[![CI](https://github.com/LeaoSomogyi/lkd-mapeamento-4-net/actions/workflows/ci.yml/badge.svg)](https://github.com/LeaoSomogyi/lkd-mapeamento-4-net/actions/workflows/ci.yml)

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![C# 14](https://img.shields.io/badge/C%23-14-239120?logo=csharp&logoColor=white)
![ASP.NET Core 10](https://img.shields.io/badge/ASP.NET%20Core-10%20MVC%20%2B%20Controllers-512BD4)
![Mapperly 4.3](https://img.shields.io/badge/Mapperly-4.3.1-0A7BBB)
![AutoMapper 16.3 (comparação)](https://img.shields.io/badge/AutoMapper-16.3.0%20(compara%C3%A7%C3%A3o)-BE161E)
![MongoDB 8](https://img.shields.io/badge/MongoDB-8-47A248?logo=mongodb&logoColor=white)
![k6](https://img.shields.io/badge/k6-load%20test-7D64FF?logo=k6&logoColor=white)
![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)

Este repositório faz parte da série **"ASP.NET Core vs Spring Boot"** que publico no LinkedIn. A ideia **não** é eleger
um vencedor, e sim mostrar os pontos fortes de cada stack implementando **exatamente o mesmo contrato HTTP e o mesmo
comportamento** dos dois lados. Este é o **post #4: mapeamento de objetos**.

Até o post #3, entidade ⇄ DTO era mapeado **à mão**. Aqui os dois lados trocam a mão por um **gerador de código em
tempo de compilação**:

- **Java:** o **MapStruct**, um annotation processor do `javac`.
- **.NET (este repo):** o [**Mapperly**](https://mapperly.riok.app), um source generator do Roslyn. É o **par do
  MapStruct** no .NET: você escreve a assinatura e as exceções à convenção, o compilador escreve o corpo, e erro de
  mapeamento quebra o build. Nada de reflection em runtime; o código gerado é C# comum, legível, no disco.

E como o mapper mais usado do .NET é o [**AutoMapper**](https://github.com/LuckyPennySoftware/AutoMapper)
(convenção + expressões compiladas em **runtime**), ele também está aqui, **como comparação**: a mesma API, a mesma
interface, trocando só `App:Mapper=automapper`. A seção [**"E o AutoMapper?"**](#11-e-o-automapper) põe o mesmo
mapeamento nos três (MapStruct x Mapperly x AutoMapper) e a peça 6 mede AutoMapper x Mapperly **no mesmo app**.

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
12. [Consumo de RAM: AutoMapper x Mapperly no mesmo app](#12-consumo-de-ram-automapper-x-mapperly-no-mesmo-app)
13. [Testes](#13-testes)
14. [Performance (k6)](#14-performance-k6)
15. [Estrutura de pastas](#15-estrutura-de-pastas)
16. [Licença](#16-licença)

---

## 1. O que este repo demonstra

Seis peças, cada uma com um endpoint (ou teste) que deixa o comportamento do mapper **visível**:

1. **Mapeamento rico sem banco** — `GET /api/mapping/showcase`: renomear (`name` → `title`), **achatar** objeto
   aninhado (`supplier.name` → `supplierName`, **por convenção**, sem configurar), enum → enum com nomes diferentes,
   data → texto com formato explícito, lista aninhada com renomeação, campo calculado e campo de origem ignorado.
2. **"Shapes" escolhidos em runtime** — `GET /api/products/{id}?shape=detail|card|label`: a forma da resposta é decidida
   pela query string. **Pronto no Spring** (`ConversionService`), **à mão aqui** (um registry de ~40 linhas com os
   métodos gerados pelo Mapperly). No modo AutoMapper, o `IMapper.Map(obj, origem, destino)` é o equivalente pronto.
3. **Projeção no banco a partir do mapper** — `GET /api/products/cards`: o Mapperly gera
   `IQueryable<ProductCard> ProjectToCard(IQueryable<Product>)`, um `Select` que o LINQ do driver do Mongo traduz para
   **`$project`**: só `_id`, `name` e `price` saem do banco. **Pronto aqui**, à mão no Spring.
4. **Atualização parcial** — `PATCH /api/products/{id}`: um mapper `void` aplica o patch **sobre** a entidade
   existente e **ignora `null`** (`AllowNullPropertyAssignment = false`).
5. **Erro de mapeamento é erro de compilação** — destino sem origem = **build quebrado** (`RMG012` como erro no
   `.editorconfig`), como o `unmappedTargetPolicy = ERROR` do MapStruct. **Os dois têm pronto.** (No AutoMapper, só se
   você chamar `AssertConfigurationIsValid()`: este repo chama no startup e num teste.)
6. **Consumo de RAM** — `GET /api/diagnostics/memory` (RSS, pico, heap, alocação total, coletas) e
   `GET /api/diagnostics/mapping-cost` (bytes e nanossegundos por mapeamento), medidos com **Mapperly** e com
   **AutoMapper** no mesmo app, e gravados pelo k6.

Além disso (herdado dos posts anteriores): CRUD com **MVC + Repository** sobre o MongoDB (documento **idêntico** ao do
Spring Data), **ProblemDetails (RFC 9457)** com `correlationId` em toda resposta de erro, API key nas operações de
escrita (inclusive o `PATCH`), **Swagger/OpenAPI** nativo, **Central Package Management**, testes com
`WebApplicationFactory<Program>` (rodando com os **dois** mappers) e k6.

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
        DC[DiagnosticsController]
        PS[ProductService]
        CS[CatalogService<br/>dados fixos]
        MD[MemoryDiagnostics]
        IR[(IProductRepository)]
        MR[MongoProductRepository]
    end

    subgraph Mapping["Mapping/"]
        IPM{{IProductMapping<br/>App:Mapper}}
        ML["Mapperly/ (padrão)<br/>ProductMapper · ProductPatchMapper<br/>CatalogEntryMapper (gerados no build)<br/>+ MapperRegistry à mão"]
        AM["AutoMapper/ (comparação)<br/>ProductProfile · CatalogProfile<br/>IMapper (runtime)"]
    end

    DB[(MongoDB<br/>lkd.products)]

    Client --> EH --> CID --> MVC --> PC & MC & DC
    PC --> PS --> IR --> MR --> DB
    MC --> CS
    DC --> MD
    PC -. "?shape=" .-> IPM
    PS & CS & MD & MR -.-> IPM
    IPM -.-> ML
    IPM -. "App:Mapper=automapper" .-> AM
```

`IProductMapping` é a interface **da aplicação** (`ToResponse`, `ToEntity`, `ApplyPatch`, `ToShape`, `ProjectToCard`,
`ToView`). Services, controllers e repository só conhecem ela; `App:Mapper` (env `App__Mapper`) escolhe a
implementação no startup: `mapperly` (padrão) ou `automapper`. Qualquer outro valor derruba o startup com uma mensagem
clara (`App:Mapper inválido: 'xyz'. Use 'mapperly' (padrão) ou 'automapper'.`). O AutoMapper fica **registrado sempre**
(é o que alimenta o modo `automapper`, os testes e o `AssertConfigurationIsValid()` do startup).

### Quando o mapper nasce

```mermaid
flowchart LR
    subgraph MAPPERLY["Mapperly (este repo, padrão)"]
        direction LR
        M1["ProductMapper.cs<br/>[Mapper] static partial"] --> M2["dotnet build<br/>+ source generator (Roslyn)"]
        M2 --> M3["ProductMapper.g.cs<br/>(C# comum, em obj/)"]
        M3 --> M4["método estático:<br/>ProductMapper.ToResponse(p)"]
    end

    subgraph JAVA["MapStruct (repo irmão)"]
        direction LR
        J1["ProductMapper.java<br/>@Mapper interface"] --> J2["mvn compile<br/>+ annotation processor"]
        J2 --> J3["ProductMapperImpl.java<br/>(em target/)"]
        J3 --> J4["bean do Spring"]
    end

    subgraph AUTO["AutoMapper (comparação)"]
        direction LR
        A1["ProductProfile.cs<br/>CreateMap / ForMember / ForCtorParam"] --> A2["dotnet build<br/>(o profile é código comum)"]
        A2 --> A3["STARTUP: MapperConfiguration<br/>lê os profiles por reflection<br/>e monta uma árvore de expressão<br/>por par de tipos"]
        A3 --> A4["1ª chamada de cada par:<br/>Expression.Compile()<br/>→ delegate em memória"]
        A4 --> A5["IMapper.Map&lt;T&gt;(obj)"]
    end
```

A diferença que importa para o post: **onde o erro aparece e onde o código mora**. No MapStruct e no Mapperly, o
mapper é código gerado no build (erro = build quebrado; o gerado fica em disco, dá para ler e revisar no PR). No
AutoMapper, o mapper é **dado** (a configuração) que vira **código** dentro do processo (erro = exceção na validação ou
na primeira chamada; os planos compilados ficam na memória enquanto o processo viver).

### `GET /api/products/cards`: onde a projeção acontece

```mermaid
sequenceDiagram
    autonumber
    participant C as Cliente
    participant PC as ProductsController
    participant PS as ProductService
    participant R as MongoProductRepository
    participant MP as ProductMapper.ProjectToCard<br/>(gerado pelo Mapperly)
    participant D as LINQ do driver (LINQ3)
    participant M as MongoDB

    C->>PC: GET /api/products/cards?limit=50
    PC->>PS: GetCardsAsync(50)
    PS->>R: GetCardsAsync(clamp(50) = 50)
    R->>MP: collection.AsQueryable().OrderBy(Id).Take(50)
    MP-->>R: Queryable.Select(x => new ProductCard { Id, Title = x.Name, Price })
    R->>D: MongoQueryable.ToListAsync(query)
    D->>M: aggregate [ $sort {_id:1}, $limit 50, $project {_id, Title:"$name", Price:"$price"} ]
    M-->>D: só _id, name→Title, price (sku, stock e createdAt nem saem do banco)
    D-->>R: List<ProductCard>
    R-->>C: 200 [{"id","title","price"}, ...]
```

No modo AutoMapper, o passo 4 é `query.ProjectTo<ProductCard>(config)`, com o **mesmo** `$project` no fim. No Java,
o passo 4 não existe: o MapStruct só mapeia objetos em memória. O repo irmão escreve a lista de campos à mão
(`Query.fields().include("name").include("price")`) e trava essa lista com um teste contra o `ProductCardMapper`.

## 3. Como rodar

**Pré-requisito: só Docker** (com Docker Compose v2). Não precisa ter o .NET SDK instalado para subir a aplicação.

```bash
docker compose up --build                        # Mapperly (padrão)
APP_MAPPER=automapper docker compose up --build  # AutoMapper (comparação, mesma API)
```

- API: <http://localhost:8082>
- **Swagger UI: <http://localhost:8082/swagger>** (documento OpenAPI em <http://localhost:8082/openapi/v1.json>)
- MongoDB: `localhost:27017` (se a porta estiver ocupada, por exemplo pelo compose do repo Java, use
  `MONGO_PORT=27018 docker compose up --build`)
- API key padrão: `lkd-demo-key` (troque com `API_KEY=minha-chave docker compose up --build`)
- No log do startup aparece uma linha `Memória: heap máximo disponível ... MiB, Server GC True, ..., mapper mapperly`
  (ver seção 12) e, sem chave de licença do AutoMapper, **um warning** de licença: ele aparece **só no modo `automapper`**,
  porque é quando a configuração do AutoMapper é montada (ver seção 11).

> Sem Docker, com o .NET 10 SDK e um Mongo local: `dotnet run --project src/Lkd.Mapeamento.Api`
> (sobe em <http://localhost:8082> pelo `launchSettings.json`; `App__Mapper=automapper dotnet run ...` para a comparação).

### Testando pelo Swagger

1. Abra <http://localhost:8082/swagger> e clique em **Authorize**.
2. Informe `lkd-demo-key` (header `X-Api-Key`), confirme em **Authorize** e feche a janela.
3. Em **POST /api/products**, clique em **Try it out** → **Execute**: o corpo de exemplo já vem preenchido (`201`).
   Depois, copie o `id` e teste o **GET** com `shape=card`/`label`, o **PATCH** (o exemplo muda só o `price`) e os
   endpoints da tag **Diagnostics**.

### Exemplos com `curl`

```bash
BASE=http://localhost:8082
KEY=lkd-demo-key
CT='Content-Type: application/json'

curl -s $BASE/health
# {"status":"UP","stack":"aspnetcore-10","mapper":"mapperly"}     (com APP_MAPPER=automapper: "mapper":"automapper")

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
curl -s "$BASE/api/products/$ID?shape=detail"  # idem, mas pelo registry (tipo escolhido em runtime)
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

# --- Peça 6: memória ------------------------------------------------------------------------
curl -s $BASE/api/diagnostics/memory
# {"stack":"aspnetcore-10","mapper":"mapperly","rssBytes":...,"peakRssBytes":...,"heapUsedBytes":...,
#  "heapCommittedBytes":...,"totalAllocatedBytes":...,"gcCount":...,"uptimeMs":...}
curl -s "$BASE/api/diagnostics/mapping-cost?iterations=100000"
# {"mapper":"mapperly","iterations":100000,"bytesPerOp":...,"nsPerOp":...,"checksum":700000}
```

O [`scripts/smoke.sh`](scripts/smoke.sh) faz tudo isso (e confere cada resposta) — é o mesmo arquivo, byte a byte,
do repo Java: `BASE_URL=http://localhost:8082 ./scripts/smoke.sh`. Ele passa com qualquer um dos dois mappers.

## 4. Tour pelo código

| Peça | Arquivo | O que faz |
|---|---|---|
| — | [`Mapping/IProductMapping.cs`](src/Lkd.Mapeamento.Api/Mapping/IProductMapping.cs) | A interface da aplicação; as duas implementações ficam atrás dela |
| — | [`Configuration/MappingConfiguration.cs`](src/Lkd.Mapeamento.Api/Configuration/MappingConfiguration.cs) | `AddAutoMapper(cfg => ...)` (sempre) + escolha por `App:Mapper` (`mapperly` padrão) |
| 1 | [`Mapping/Mapperly/CatalogEntryMapper.cs`](src/Lkd.Mapeamento.Api/Mapping/Mapperly/CatalogEntryMapper.cs) | Todas as regras do showcase: `[MapProperty]`, `StringFormat`, `Use`, `[MapEnumValue]` |
| 2/3 | [`Mapping/Mapperly/ProductMapper.cs`](src/Lkd.Mapeamento.Api/Mapping/Mapperly/ProductMapper.cs) | Os 3 shapes, `ProjectToCard` (`IQueryable`), POST/PUT e o `ObjectIdOf` inlinável |
| 4 | [`Mapping/Mapperly/ProductPatchMapper.cs`](src/Lkd.Mapeamento.Api/Mapping/Mapperly/ProductPatchMapper.cs) | PATCH: método `void`, `AllowNullPropertyAssignment = false` |
| 2 | [`Mapping/Mapperly/IObjectMapper.cs`](src/Lkd.Mapeamento.Api/Mapping/Mapperly/IObjectMapper.cs) · [`MapperRegistry.cs`](src/Lkd.Mapeamento.Api/Mapping/Mapperly/MapperRegistry.cs) | O "conversion service" **à mão** (`FrozenDictionary<(Type, Type), Func<object, object>>`) |
| — | [`Mapping/Mapperly/MapperlyProductMapping.cs`](src/Lkd.Mapeamento.Api/Mapping/Mapperly/MapperlyProductMapping.cs) | `IProductMapping` do modo padrão: delega para os métodos estáticos gerados |
| 5 | [`.editorconfig`](.editorconfig) · [`Lkd.Mapeamento.Api.csproj`](src/Lkd.Mapeamento.Api/Lkd.Mapeamento.Api.csproj) | `RMG012` = erro de compilação; `EmitCompilerGeneratedFiles`; Mapperly com `ExcludeAssets="runtime"` |
| 2 | [`Controllers/ProductsController.cs`](src/Lkd.Mapeamento.Api/Controllers/ProductsController.cs) | Dicionário de shapes, 400 "Unknown shape" (antes do 404) e `mapping.ToShape(product, shapeType)` |
| 3 | [`Repositories/MongoProductRepository.cs`](src/Lkd.Mapeamento.Api/Repositories/MongoProductRepository.cs) | `CardsQuery` (`OrderBy` + `Take` + projeção do mapper) e `MongoQueryable.ToListAsync` |
| 4 | [`Dtos/ProductPatch.cs`](src/Lkd.Mapeamento.Api/Dtos/ProductPatch.cs) · [`Dtos/NotBlankIfPresentAttribute.cs`](src/Lkd.Mapeamento.Api/Dtos/NotBlankIfPresentAttribute.cs) | Corpo do PATCH e o "não pode ser em branco SE veio" |
| 6 | [`Services/MemoryDiagnostics.cs`](src/Lkd.Mapeamento.Api/Services/MemoryDiagnostics.cs) · [`Controllers/DiagnosticsController.cs`](src/Lkd.Mapeamento.Api/Controllers/DiagnosticsController.cs) | `/proc/self/status`, `GC.*` e o microbenchmark do mapper |
| comparação | [`Mapping/AutoMapper/`](src/Lkd.Mapeamento.Api/Mapping/AutoMapper) | `CatalogProfile` (showcase), `ProductProfile` (shapes, card, POST/PUT, PATCH com `Condition`), `AutoMapperProductMapping` (`IMapper.Map(obj, tipo, tipo)`, `ProjectTo`) |
| 5 (AutoMapper) | [`Program.cs`](src/Lkd.Mapeamento.Api/Program.cs) | `AssertConfigurationIsValid()` no startup (`App:ValidateMappings`) e o log de memória |

## 5. Regra por regra

O showcase inteiro em [`CatalogEntryMapper.cs`](src/Lkd.Mapeamento.Api/Mapping/Mapperly/CatalogEntryMapper.cs). A
coluna do MapStruct é a do [repo irmão](https://github.com/LeaoSomogyi/lkd-mapeamento-4-java); a do AutoMapper é a
[`CatalogProfile.cs`](src/Lkd.Mapeamento.Api/Mapping/AutoMapper/CatalogProfile.cs) deste repo (o código dos três lado a
lado está na [seção 11](#o-mesmo-showcase-nos-três)).

| Regra | Mapperly (este repo) | MapStruct (Java) | AutoMapper (comparação) |
|---|---|---|---|
| mesmo nome (`id`, `sku`, `price`) | automático | automático | automático |
| renomear `name` → `title` | `[MapProperty(nameof(CatalogEntry.Name), nameof(CatalogEntryView.Title))]` | `@Mapping(target = "title", source = "name")` | `.ForCtorParam(nameof(CatalogEntryView.Title), o => o.MapFrom(s => s.Name))` |
| achatar `supplier.name` → `supplierName` (e `country`) | **automático por convenção** (`SupplierName` = `Supplier` + `Name`): nenhuma linha | explícito: `@Mapping(target = "supplierName", source = "supplier.name")` (e o `country`) | **automático por convenção** (vale também para parâmetro de construtor) |
| enum → enum com nomes diferentes | método `ToAvailability` com `[MapEnumValue(StockStatus.Low, Availability.LowStock)]` (×3) + `[MapProperty(nameof(CatalogEntry.Status), nameof(CatalogEntryView.Availability))]` | `@ValueMapping(source = "LOW", target = "LOW_STOCK")` (×3) + `@Mapping(target = "availability", source = "status")` | `CreateMap<StockStatus, Availability>().ConvertUsing(s => ToAvailability(s))` + `ForCtorParam(nameof(...Availability), o => o.MapFrom(s => s.Status))` |
| data → texto com formato explícito | `[MapProperty(..., StringFormat = "yyyy-MM-dd")]` | `@Mapping(target = "releaseDate", dateFormat = "yyyy-MM-dd")` | `.ForCtorParam(nameof(...ReleaseDate), o => o.MapFrom(s => s.ReleaseDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)))` |
| lista aninhada com renomeação | `ToVariantView(Variant)` com `[MapProperty(nameof(Variant.ColorName), nameof(VariantView.Color))]`, usado para cada item | `VariantView toView(Variant v)` com `@Mapping(target = "color", source = "colorName")` | `CreateMap<Variant, VariantView>().ForCtorParam(nameof(VariantView.Color), o => o.MapFrom(s => s.ColorName))` |
| campo calculado (`totalStock`) | `[MapProperty(nameof(CatalogEntry.Variants), nameof(CatalogEntryView.TotalStock), Use = nameof(SumStock))]` + `private static int SumStock(IReadOnlyList<Variant> v)` | `@Mapping(target = "totalStock", source = "variants", qualifiedByName = "sumStock")` + `@Named("sumStock")` | `.ForCtorParam(nameof(...TotalStock), o => o.MapFrom(s => s.Variants.Sum(v => v.Stock)))` |
| campo de origem ignorado (`internalCode`) | nada (`RequiredMappingStrategy.Target` só cobra o destino) | nada (`unmappedTargetPolicy` só olha o destino) | nada (a validação olha só o destino) |

O mapper completo, do jeito que está no arquivo (sem os comentários):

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
  não achar a origem, o build quebra, então a mágica tem rede de segurança. (O AutoMapper achata pela mesma convenção,
  mas descobre que ela falhou só no `AssertConfigurationIsValid()`.)
- **`Use = nameof(SumStock)` é o `qualifiedByName` do Mapperly**: os tipos do método precisam bater **exatamente**
  com os da origem (`IReadOnlyList<Variant>`) e do destino (`int`). No AutoMapper, o equivalente é uma lambda no
  `MapFrom` (`s => s.Variants.Sum(v => v.Stock)`), que é onde ele brilha.

## 6. O código gerado

O Mapperly gera C# **comum**. Para ver no disco, o `.csproj` da API liga:

```xml
<EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
```

e, depois de um `dotnet build`, os arquivos ficam em
`src/Lkd.Mapeamento.Api/obj/<Configuration>/net10.0/generated/Riok.Mapperly/Riok.Mapperly.MapperGenerator/`
(`ProductMapper.g.cs`, `ProductPatchMapper.g.cs`, `CatalogEntryMapper.g.cs`). No Visual Studio/Rider, "Go to
Implementation" no método `partial` leva direto para lá. O job `build-test` do CI imprime um trecho deles.

O `ApplyPatch` (peça 4), exatamente como o Mapperly 4.3.1 o gerou no CI:

```csharp
// <auto-generated />
#nullable enable
namespace Lkd.Mapeamento.Api.Mapping.Mapperly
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

E a projeção da peça 3 (também copiada do CI): um `Queryable.Select` com uma **árvore de expressão** (não um delegate),
que é o que o driver do Mongo consegue traduzir:

```csharp
return global::System.Linq.Queryable.Select(
    query,
    x => new global::Lkd.Mapeamento.Api.Dtos.ProductCard()
    {
        Id = x.Id!,          // ObjectIdOf(...) INLINADO pelo Mapperly
        Title = x.Name,      // a regra do ToCard
        Price = x.Price,
    }
);
```

A consulta que o driver monta com isso (o `ToString()` do `IQueryable`, sem conectar no banco; teste
`CardsProjectionTests.Projection_becomes_a_project_stage_in_mongo`, que roda nos **dois** mappers e confere o
`$project` com `$name`; formato aproximado):

```text
lkd.products.Aggregate([{ "$sort" : { "_id" : 1 } }, { "$limit" : 10 },
  { "$project" : { "_id" : "$_id", "Title" : "$name", "Price" : "$price" } }])
```

> O nome do campo de **saída** do `$project` é o da propriedade C# (`Title`), porque o driver monta um class map
> para o `ProductCard` só para ler o resultado de volta. O JSON da API continua `title` (camelCase do STJ).

O AutoMapper **não gera arquivo**: o mesmo PATCH vira uma árvore de expressão montada e compilada dentro do processo
(ver ["O que o AutoMapper faz em runtime"](#o-que-o-automapper-faz-em-runtime)).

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

2. Rode `dotnet build`. Resultado esperado (formato da mensagem do Mapperly; caminho, linha e coluna variam):

   ```text
   src/Lkd.Mapeamento.Api/Mapping/Mapperly/CatalogEntryMapper.cs(33,5): error RMG012: The member Color on the mapping
   target type Lkd.Mapeamento.Api.Dtos.CatalogEntryView was not found on the mapping source type
   Lkd.Mapeamento.Api.Catalog.CatalogEntry [.../src/Lkd.Mapeamento.Api/Lkd.Mapeamento.Api.csproj]

   Build FAILED.
   ```

3. Agora apague a linha `dotnet_diagnostic.RMG012.severity = error` do [`.editorconfig`](.editorconfig) e rode de novo:
   **compila**, com `warning RMG012`, e o `color` sai `""` em produção. É por isso que a linha existe:
   **os diagnósticos do Mapperly são warnings por padrão** e a série não liga `TreatWarningsAsErrors`.

Duas variações que mostram o resto do quadro:

- **Parâmetro novo no record posicional** (`..., IReadOnlyList<VariantView> Variants, string Color)`): o Mapperly não acha
  construtor com todos os argumentos mapeáveis → `error RMG013: Lkd.Mapeamento.Api.Dtos.CatalogEntryView has no accessible
  constructor with mappable arguments`. Esse já é **erro por padrão**, com ou sem `.editorconfig`.
- **Propriedade `required` nova** (ex.: no `ProductCard`): `error RMG023: Required member ... was not found on the mapping
  source type ...`, também erro por padrão.

No Java, o mesmo experimento (`String color` no record `CatalogEntryView`) dá
`error: Unmapped target property: "color".` graças ao `unmappedTargetPolicy = ReportingPolicy.ERROR`.

### E no AutoMapper? Compila.

Com o `.editorconfig` sem a linha do `RMG012` (para o Mapperly não quebrar antes), o mesmo `Color` **compila** no
AutoMapper. O erro só aparece porque este repo chama `AssertConfigurationIsValid()` em dois lugares escritos à mão:

- `dotnet test`: `AutoMapperConfigurationTests.Profiles_of_the_api_are_valid` falha;
- a aplicação **não sobe**, porque o [`Program.cs`](src/Lkd.Mapeamento.Api/Program.cs) valida no startup (no modo `automapper`; no modo `mapperly` o teste é quem pega).

A mensagem _(formato do AutoMapper 16.3, conferido no código-fonte de `AutoMapperConfigurationException`)_:

```text
AutoMapper.AutoMapperConfigurationException:
Unmapped members were found. Review the types and members below.
Add a custom mapping expression, ignore, add a custom resolver, or modify the source/destination type
For no matching constructor, add a no-arg ctor, add optional arguments, or map all of the constructor parameters
=====================================================================================================
CatalogEntry -> CatalogEntryView (Destination member list)
Lkd.Mapeamento.Api.Catalog.CatalogEntry -> Lkd.Mapeamento.Api.Dtos.CatalogEntryView (Destination member list)

Unmapped properties:
Color
```

Com `App__ValidateMappings=false`, a aplicação **sobe** no modo `automapper` e `color` sai `""`, em silêncio. O teste
`Destination_member_without_source_is_reported_by_the_validation_not_by_the_compiler` faz esse experimento dentro da
suíte.

## 8. Pegadinhas

As do AutoMapper estão na [seção 11](#as-pegadinhas-do-automapper).

### 1. `DateOnly` → `string` sem `StringFormat` depende da cultura

Sem o `StringFormat`, o Mapperly gera `source.ReleaseDate.ToString()`: em pt-BR, `15/12/2026`; na cultura invariante
(a do container, com `InvariantGlobalization`), `12/15/2026`. Com `StringFormat = "yyyy-MM-dd"` sai `2026-12-15` em
qualquer cultura (teste `Release_date_format_does_not_depend_on_the_current_culture`, que roda em pt-BR, nos dois
mappers). Para controlar também o calendário, o Mapperly tem `[FormatProvider]`.

### 2. `[RegularExpression]` aceita `""`

O `RegularExpressionAttribute` só aplica a regex em string **não vazia**: `{"name":""}` passaria. O `[Required]` também
não serve (rejeita o `null`, que no PATCH quer dizer "não mexa"). Solução: um atributo de 10 linhas,
[`[NotBlankIfPresent]`](src/Lkd.Mapeamento.Api/Dtos/NotBlankIfPresentAttribute.cs). Os dois comportamentos têm teste.

### 3. `AllowNullPropertyAssignment` é do mapper inteiro

Na 4.3 ele só existe no `[Mapper]` (não há atributo por método). Ligar no `ProductMapper` mudaria o POST/PUT também,
por isso o PATCH tem um mapper só dele
([`ProductPatchMapper`](src/Lkd.Mapeamento.Api/Mapping/Mapperly/ProductPatchMapper.cs)). E uma honestidade: como as
propriedades do `Product` **não são anuláveis**, o Mapperly já pularia o `null` com a configuração padrão
(`ThrowOnPropertyMappingNullMismatch = false` = "null para destino não anulável: ignora"). O flag deixa a intenção
explícita e protege o dia em que o produto ganhar uma propriedade anulável.

### 4. Projeção: `required`/`init` em vez de record posicional, e cuidado com `?? ""`

- O `ProductCard` tem `required ... { get; init; }`: o Mapperly (e o `ProjectTo`) geram `new ProductCard { ... }` (um
  `MemberInit`), que o LINQ do driver traduz sem precisar casar parâmetro de construtor com propriedade.
- `Product.Id` é `string?` e `ProductCard.Id` é `string`. Por padrão o Mapperly resolve isso com `x.Id ?? ""`. Em
  memória, ótimo; dentro do `IQueryable`, vira um `$ifNull` entre o `_id` (serializado como **ObjectId**) e a string
  `""`, e o driver recusa ("argument serializers are not compatible"). A saída foi um método **inlinável**,
  `ObjectIdOf(string? id) => id!`, usado só nesse campo (`[UserMapping(Default = false)]` + `Use = nameof(ObjectIdOf)`):
  na projeção ele vira só `x.Id`.
- A regra `Name → Title` fica no `ToCard`; o `ProjectToCard` não tem atributo nenhum. O Mapperly usa a configuração
  do mapeamento `Product → ProductCard` do mesmo mapper ao montar o `Select`. Uma regra, dois usos.

### 5. `ToListAsync` ambíguo no .NET 10

O `System.Linq.AsyncEnumerable` (novo no .NET 10) e o driver do Mongo têm `ToListAsync`. Lição do post #1: chamar a
versão do driver na forma estática, `MongoQueryable.ToListAsync(query, ct)`.

### 6. Diagnósticos do Mapperly são warnings por padrão

Sem o `.editorconfig`, destino sem origem compila e sai com o valor default (seção 7). E o `.editorconfig` precisa ir
para **dentro** do build do Docker (`COPY .editorconfig ...` no Dockerfile), senão a imagem compila com a regra
mais frouxa que o `dotnet build` local.

### 7. Mapper estático não vai para o container

O Mapperly não gera registro em DI (nem precisa: não há estado). Quem vai para o container é o `IProductMapping`
(singleton), que monta o registry à mão. E o pacote entra com `ExcludeAssets="runtime" PrivateAssets="all"`: os
atributos têm `[Conditional]` e somem do IL, então o assembly da API **nem referencia** o Mapperly (teste
`Mapperly_is_not_a_runtime_dependency_but_AutoMapper_is`).

### 8. `?shape=` vazio vira `null` no model binding

O MVC converte string vazia da query em `null` (`ConvertEmptyStringToNull`), e o vazio cairia no padrão `detail`. O
contrato diz que vazio é **400**, então o controller confere a query string crua.

### 9. Acentos e enum no JSON (lição do post #3)

Sem o encoder, `mecânico` sai escapado; sem o `JsonStringEnumConverter(SnakeCaseUpper)`, `availability` sai `1`.
É tudo o que sobrou do post #3 em [`JsonConfiguration.cs`](src/Lkd.Mapeamento.Api/Configuration/JsonConfiguration.cs).

### 10. Lições dos posts #1 a #3 já aplicadas

`OpenApiSecuritySchemeReference` com `context.Document` (senão `"security": [{}]`), números sem `["integer","string"]`,
`[ProducesResponseType]` 201/204, `Examples` em vez de `Example`, modelos em `Microsoft.OpenApi` (2.x),
`ValidateOnBuild`. A diferença intencional continua: POST/PATCH **sem chave** e com **corpo inválido** dá **400**
aqui e **401** no Spring (o `ModelStateInvalidFilter` roda antes do filtro da API key).

## 9. Lado a lado com o Spring Boot

| Conceito | Mapperly (.NET, este repo) | MapStruct (Java) | AutoMapper (.NET, comparação) |
|---|---|---|---|
| Quando o mapper nasce | compile-time (Roslyn) | compile-time (`javac`) | **runtime** (startup: profiles → expressões compiladas) |
| Declarar o mapper | `[Mapper] static partial class` | `@Mapper interface` | `class XProfile : Profile` + `CreateMap<A, B>()` |
| Configuração compartilhada | propriedades do `[Mapper]` (ou `[MapperDefaults]` no assembly) | `@MapperConfig` + `@Mapper(config = ...)` | `cfg.AddProfile<...>()` / opções do `IMapperConfigurationExpression` |
| Renomear | `[MapProperty(nameof(A.X), nameof(B.Y))]` | `@Mapping(source = "x", target = "y")` | `ForMember(d => d.Y, o => o.MapFrom(s => s.X))` / `ForCtorParam` |
| Achatar | convenção (`SupplierName`) ou `[MapProperty("Supplier.Name", ...)]` | `@Mapping(source = "supplier.name", ...)` | convenção |
| Ignorar destino | `[MapperIgnoreTarget(nameof(B.Id))]` | `@Mapping(target = "id", ignore = true)` | `ForMember(d => d.Id, o => o.Ignore())` |
| Enum → enum | `[MapEnumValue(A.X, B.Y)]` | `@ValueMapping(source = "X", target = "Y")` | `ConvertUsing(...)` (padrão: por nome, depois por **valor**) |
| Formato de data/número | `StringFormat = "yyyy-MM-dd"` | `dateFormat = "yyyy-MM-dd"` / `numberFormat` | `MapFrom(s => s.D.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))` |
| Método próprio para um campo | `Use = nameof(Metodo)` | `qualifiedByName` + `@Named` | `MapFrom(s => ...)` (lambda) |
| Campo a partir do objeto inteiro | `[MapPropertyFromSource(nameof(B.Text), Use = ...)]` | `@Mapping(target = "text", expression = "java(...)")` | `MapFrom(s => LabelText(s))` |
| Atualizar objeto existente | método `void` com o destino como 2º parâmetro | `@MappingTarget` | `mapper.Map(src, dest)` |
| Ignorar `null` no update | `AllowNullPropertyAssignment = false` | `NullValuePropertyMappingStrategy.IGNORE` | `ForAllMembers(o => o.Condition((s, d, m) => m != null))` |
| Destino sem origem = erro | `RequiredMappingStrategy.Target` + `RMG012` como erro (**build**) | `unmappedTargetPolicy = ERROR` (**build**) | `AssertConfigurationIsValid()` (**você chama**) |
| Integração com DI | classe estática (ou `AddSingleton` à mão) | `componentModel = "spring"` (vira `@Component`) | `AddAutoMapper(...)` (`IMapper` transient, config singleton) |
| Herança/polimorfismo | `[MapDerivedType]` | `@SubclassMapping` | `Include<>` / `IncludeBase<>` |
| Antes/depois do mapeamento | não tem: um método seu que chama o gerado | `@BeforeMapping` / `@AfterMapping` | `BeforeMap` / `AfterMap` |
| Conversão escolhida em runtime | **à mão** (`IObjectMapper`/`MapperRegistry`) | **`ConversionService`** (pronto) | **`IMapper.Map(obj, tipo, tipo)`** (pronto) |
| Projeção para consulta | **`IQueryable<T>` gerado** (vira `$project`/SQL) | não tem (lista de campos à mão) | **`ProjectTo<T>(config)`** |
| Onde ver o gerado | `obj/.../generated/Riok.Mapperly/` (`EmitCompilerGeneratedFiles`) | `target/generated-sources/annotations/` | não há: expressões compiladas em memória |
| Licença | Apache 2.0 | Apache 2.0 | dual: RPL 1.5 + comercial (desde a 15) |

### O que um lado tem pronto e o outro codifica à mão

| Recurso | Tem pronto | No outro lado, à mão | Onde fica observável |
|---|---|---|---|
| **Conversão genérica "objeto → tipo escolhido em runtime"** | **Spring**: `ConversionService` (cada mapper MapStruct é um `Converter` registrado sozinho) | **.NET + Mapperly**: `MapperRegistry` de ~40 linhas (seção 10). Quem usa AutoMapper tem o `IMapper.Map(obj, origem, destino)` pronto | peça 2: `?shape=card` e `?shape=label` |
| **Projeção no banco derivada do mapper** | **.NET**: `ProjectToCard` gerado pelo Mapperly (ou `ProjectTo<T>` do AutoMapper) → `$project` | **Spring**: `Query.fields()` à mão + teste que trava DTO e projeção | peça 3: `GET /api/products/cards` |
| **Erro de mapeamento no build** | **os dois**: `ReportingPolicy.ERROR` (MapStruct) e `RMG012` como erro (Mapperly) | (no AutoMapper: `AssertConfigurationIsValid()`, chamado por você) | peça 5: seção 7 |

## 10. O que o .NET não tem pronto (e tudo bem)

**Conversão genérica "objeto → tipo escolhido em runtime".** No Spring, o `ConversionService` é do próprio framework:
cada mapper MapStruct estende `Converter<Product, X>`, vira bean e o Spring Boot o registra sozinho no
`mvcConversionService`; o controller chama `conversionService.convert(product, shapeType)`. No ASP.NET Core não existe
um conversor genérico, e o Mapperly gera métodos **tipados**. Aqui são ~40 linhas
([`IObjectMapper`](src/Lkd.Mapeamento.Api/Mapping/Mapperly/IObjectMapper.cs) +
[`MapperRegistry`](src/Lkd.Mapeamento.Api/Mapping/Mapperly/MapperRegistry.cs)):

```csharp
// Mapping/Mapperly/MapperlyProductMapping.cs
private readonly IObjectMapper _shapes = MapperRegistry.CreateBuilder()
    .Register<Product, ProductResponse>(ProductMapper.ToResponse)
    .Register<Product, ProductCard>(ProductMapper.ToCard)
    .Register<Product, ProductLabel>(ProductMapper.ToLabel)
    .Build();                                  // FrozenDictionary<(Type, Type), Func<object, object>>

public object ToShape(Product product, Type shapeType) => _shapes.Map(product, shapeType);

// Controllers/ProductsController.cs
return Ok(mapping.ToShape(product, shapeType));
```

Em troca: a lista é explícita (um par novo = uma linha), sem conversões "de brinde" (o `ConversionService` tem
centenas, inclusive o `ObjectToObjectConverter`, que converte sozinho por reflection se o DTO tiver um `from(Product)`,
uma pegadinha que o repo Java documenta) e sem reflection na chamada. Testes garantem que todo shape do controller
está registrado e que par não registrado é `InvalidOperationException`.

> **Para quem usa AutoMapper:** o `IMapper.Map(obj, tipoOrigem, tipoDestino)` é o equivalente pronto do
> `ConversionService` no .NET. No modo `automapper` deste repo, o `ToShape` é uma linha:
> `mapper.Map(product, typeof(Product), shapeType)`.

**E a validação em compile-time? Os dois têm pronto.** `unmappedTargetPolicy = ReportingPolicy.ERROR` no MapStruct,
`RMG012` como erro no Mapperly (seção 7). É justamente aqui que o AutoMapper difere: ele só valida se você chamar
`AssertConfigurationIsValid()` (seção 11).

> E o contrário: o **MapStruct não gera projeção**. O repo Java escreve `Query.fields().include("name").include("price")`
> à mão, alinhado com o `ProductCardMapper`, e um teste trava os dois juntos (a projeção por DTO do Spring Data casa por
> **nome** de propriedade e não sabe que `title` vem de `name`). Aqui é o `ProjectToCard` gerado. Veja "O que o Spring
> não tem pronto (e tudo bem)" no [repo irmão](https://github.com/LeaoSomogyi/lkd-mapeamento-4-java).

## 11. E o AutoMapper?

O **AutoMapper** (Jimmy Bogard, hoje mantido pela LuckyPennySoftware) é o mapper mais usado do .NET. Por isso ele está
neste repo, **inteiro e funcionando**: `APP_MAPPER=automapper docker compose up --build` sobe a mesma API, com o mesmo
contrato, passando no mesmo `smoke.sh` e nas mesmas suítes de teste. Esta seção é o "slide extra" do post.

### O mesmo showcase nos três

A peça 1 (`CatalogEntry` → `CatalogEntryView`), copiada dos arquivos (sem os comentários).

**MapStruct** ([`CatalogEntryMapper.java`](https://github.com/LeaoSomogyi/lkd-mapeamento-4-java/blob/main/src/main/java/br/com/leaosomogyi/lkd/mapeamento/mapping/CatalogEntryMapper.java), repo irmão):

```java
@Mapper(config = LkdMapperConfig.class)
public interface CatalogEntryMapper {

    @Mapping(target = "title", source = "name")
    @Mapping(target = "supplierName", source = "supplier.name")
    @Mapping(target = "supplierCountry", source = "supplier.country")
    @Mapping(target = "availability", source = "status")
    @Mapping(target = "releaseDate", dateFormat = "yyyy-MM-dd")
    @Mapping(target = "totalStock", source = "variants", qualifiedByName = "sumStock")
    CatalogEntryView toView(CatalogEntry entry);

    @ValueMapping(source = "AVAILABLE", target = "IN_STOCK")
    @ValueMapping(source = "LOW", target = "LOW_STOCK")
    @ValueMapping(source = "SOLD_OUT", target = "OUT_OF_STOCK")
    Availability toAvailability(StockStatus status);

    @Mapping(target = "color", source = "colorName")
    VariantView toView(Variant variant);

    @Named("sumStock")
    default int sumStock(List<Variant> variants) {
        if (variants == null) {
            return 0;
        }
        return variants.stream().mapToInt(Variant::stock).sum();
    }
}
```

**Mapperly** ([`Mapping/Mapperly/CatalogEntryMapper.cs`](src/Lkd.Mapeamento.Api/Mapping/Mapperly/CatalogEntryMapper.cs), este repo, padrão):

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

**AutoMapper** ([`Mapping/AutoMapper/CatalogProfile.cs`](src/Lkd.Mapeamento.Api/Mapping/AutoMapper/CatalogProfile.cs), este repo, comparação):

```csharp
public sealed class CatalogProfile : Profile
{
    public CatalogProfile()
    {
        CreateMap<CatalogEntry, CatalogEntryView>()
            .ForCtorParam(nameof(CatalogEntryView.Title), o => o.MapFrom(s => s.Name))
            .ForCtorParam(nameof(CatalogEntryView.Availability), o => o.MapFrom(s => s.Status))
            .ForCtorParam(nameof(CatalogEntryView.ReleaseDate),
                o => o.MapFrom(s => s.ReleaseDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)))
            .ForCtorParam(nameof(CatalogEntryView.TotalStock), o => o.MapFrom(s => s.Variants.Sum(v => v.Stock)));

        CreateMap<Variant, VariantView>()
            .ForCtorParam(nameof(VariantView.Color), o => o.MapFrom(s => s.ColorName));

        CreateMap<StockStatus, Availability>().ConvertUsing(s => ToAvailability(s));
    }

    public static Availability ToAvailability(StockStatus status) => status switch
    {
        StockStatus.Available => Availability.InStock,
        StockStatus.Low => Availability.LowStock,
        StockStatus.SoldOut => Availability.OutOfStock,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "StockStatus sem par em Availability."),
    };
}
```

Mesmo JSON nos três (os testes do showcase rodam com os dois mappers deste repo e comparam com o contrato). O que muda:

| | MapStruct (Java) | Mapperly (.NET, padrão) | AutoMapper (.NET, comparação) |
|---|---|---|---|
| **Quando o erro aparece** (destino sem origem) | **build** (`mvn compile`, `ReportingPolicy.ERROR`) | **build** (`dotnet build`, `RMG012` como erro) | **runtime/teste**: só no `AssertConfigurationIsValid()` (startup ou teste, se alguém chamar) |
| **Achatamento** (`supplier.name` → `supplierName`) | **explícito** (`@Mapping(source = "supplier.name")`) | **convenção** | **convenção** |
| **Data → texto** | `dateFormat = "yyyy-MM-dd"` (declarativo) | `StringFormat = "yyyy-MM-dd"` (declarativo) | `ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)` numa lambda (código seu) |
| **Enum com nomes diferentes** | `@ValueMapping` (constante sem par = erro de build) | `[MapEnumValue]` (sem par = `RMG037`/`RMG038`, erro pelo `.editorconfig`) | `ConvertUsing` + método seu; **sem ele, casa por nome e depois pelo valor numérico**, em silêncio |
| **Campo calculado** | `@Named` + `qualifiedByName` | `Use = nameof(...)` | lambda no `MapFrom` |
| **Onde o código "mora"** | gerado em disco (`target/generated-sources`) | gerado em disco (`obj/.../generated`) | expressões compiladas **em memória**, no startup/1ª chamada |
| **Dependência de runtime** | só o jar de anotações (o processor fica no build) | **nenhuma** (`ExcludeAssets="runtime"`) | a biblioteca inteira + a configuração viva no processo |
| **Licença** | Apache 2.0 | Apache 2.0 | dual (RPL 1.5 + comercial) desde a 15 |

### O que o AutoMapper faz em runtime

O AutoMapper não gera arquivo nenhum. No startup, o `MapperConfiguration`:

1. lê os profiles (reflection sobre os tipos de origem e destino, convenções de nome, `ForMember`/`ForCtorParam`);
2. ainda no construtor, "sela" a configuração: monta, para cada par de tipos, um **`TypeMap`** e uma **árvore de
   expressão** (`System.Linq.Expressions`) com o plano de execução: construtor, atribuições, conversões, condições,
   checagens de `null`, mapeamento de listas;
3. **compila** cada árvore com `Expression.Compile()` para um delegate na **primeira chamada** daquele par (ou todas de
   uma vez, se você chamar `CompileMappings()`). O delegate fica cacheado no `IConfigurationProvider` (singleton).
   O `AssertConfigurationIsValid()` valida os `TypeMap`s (um "dry run"), sem executar nenhum mapeamento.

O plano do PATCH, em C# equivalente ao que a árvore de expressão faz _(ilustrativo: o AutoMapper não emite C#; o
formato real é uma `Expression`, com checagens extras de `null` e um `try/catch` que embrulha erros em
`AutoMapperMappingException`)_. Compare com o `ApplyPatch` gerado pelo Mapperly na seção 6:

```csharp
// CreateMap<ProductPatch, Product>().ForMember(Id/CreatedAt, Ignore).ForAllMembers(o => o.Condition((s, d, m) => m != null))
(ProductPatch src, Product dest, ResolutionContext ctx) =>
{
    object resolvedName = src.Name;              // valor da ORIGEM (string?)
    if (resolvedName != null) dest.Name = src.Name;

    object resolvedPrice = src.Price;            // decimal? -> object: null quando ausente
    if (resolvedPrice != null) dest.Price = src.Price.Value;
    // ... Sku, Stock idem; Id e CreatedAt: Ignore
    return dest;
}
```

Em troca dessa mecânica, o AutoMapper entrega flexibilidade de runtime que um gerador não tem: configuração montada por
código, `MapFrom` com qualquer lambda, `IMapper.Map` com tipo escolhido na hora, `ProjectTo` a partir do mesmo mapa.

### As pegadinhas do AutoMapper

1. **A validação não é automática.** Sem `AssertConfigurationIsValid()` (num teste e/ou no startup), um campo novo no
   DTO sai com o valor default e ninguém percebe. Este repo chama nos dois lugares (seção 7).
2. **`Condition` no PATCH: `ForAllMembers` (`object`) x `ForMember` (tipo do destino).** O ponto sutil (conferido no
   código-fonte do AutoMapper 16.3, `TypeMapPlanBuilder`): a condição recebe o valor da **origem** só quando o tipo do
   parâmetro da condição aceita esse tipo. Com `ForAllMembers` ele é `object`, e o `decimal?` chega como `null`. Com
   uma `Condition` **por membro** (`ForMember(d => d.Price, ...)`, onde o membro é `decimal`), ele chega **já
   convertido** para o tipo do destino: `null` vira `0` e o PATCH zera o preço. Plano B que também funciona:
   `ForMember(d => d.Price, o => { o.PreCondition(s => s.Price.HasValue); o.MapFrom(s => s.Price!.Value); })`. O teste
   `PatchMappingTests.ApplyPatch_null_decimal_does_not_zero_the_price` roda nos dois mappers e trava isso. E
   `ForAllMembers` devolve `void`: precisa ser a **última** chamada da cadeia.
3. **Record posicional = `ForCtorParam` com o nome exato do parâmetro.** O `CatalogEntryView` é construído pelo
   construtor, e o nome é comparado **exatamente** (`"Title"`, com maiúscula, num record posicional):
   `ForCtorParam("title", ...)` não acha o parâmetro. Por isso `nameof`. (Num parâmetro de construtor sem origem, o erro
   pode sair já na **montagem** da configuração, também como `AutoMapperConfigurationException`.)
4. **Enum por valor numérico** quando os nomes não batem: `Available = 0 → InStock = 0` funciona por coincidência, até
   alguém reordenar um dos enums. E `switch` expression não cabe no `ConvertUsing` (é uma `Expression`, CS8514): a
   tabela fica num método.
5. **`MapperConfiguration` por requisição** (ou `IMapper` registrado com uma configuração nova a cada resolução): cada
   instância relê os profiles e recompila os planos. CPU e memória jogadas fora a cada chamada, e a origem de muita
   reclamação de "o AutoMapper vaza memória". O `AddAutoMapper` registra o `IConfigurationProvider` como **singleton**
   (o `IMapper` transient é só um invólucro leve); o teste
   `AutoMapperRegistrationTests.Two_requests_share_the_same_configuration_provider` confere.
6. **`Map<List<ProductCard>>` não é projeção.** `mapper.Map<List<ProductCard>>(await collection.Find(...).ToListAsync())`
   traz o documento **inteiro** do banco (todos os campos, para todos os itens) e só depois joga fora o que o card não
   usa. O `ProjectTo<ProductCard>` vira `$project` e só `_id`, `name` e `price` atravessam a rede e o heap. Carregar a
   entidade inteira para mapear 3 campos é a outra metade das reclamações de memória.

### Licença e segurança

Fatos conferidos em 14/12/2026:

- **Comercial desde a versão 15** (02/07/2025): licença dual, RPL 1.5 + licença comercial, mantida pela
  LuckyPennySoftware (Jimmy Bogard). Há uma **edição Community gratuita** para empresas com receita abaixo de
  **US$ 5 milhões/ano** e para uso educacional. Cobrar pelo trabalho é direito do mantenedor; o
  post só mostra como fica o uso.
- **Sem chave**, o AutoMapper **funciona igual** e registra **só um warning** no startup, na categoria
  `LuckyPennySoftware.AutoMapper.License`. Texto real, do log do container no CI:

  ```text
  warn: LuckyPennySoftware.AutoMapper.License[0] You do not have a valid license key for the Lucky Penny software AutoMapper. This is allowed for development and testing scenarios. If you are running in production you are required to have a licensed version. Please visit https://luckypennysoftware.com to obtain a valid license.
  ```

  A validação **só loga**: não bloqueia nenhum mapeamento. Repare no que a mensagem diz: uso em produção exige licença.
  Este é um repo de estudo. No modo Mapperly (o padrão) o AutoMapper fica registrado, mas ninguém o resolve, então a
  configuração não é montada e o warning não aparece: ele só sai com `APP_MAPPER=automapper`.
- **Com chave**: `AutoMapper:LicenseKey` na configuração (este repo repassa para `cfg.LicenseKey`) ou a variável de
  ambiente **`AUTOMAPPER_LICENSE_KEY`**, lida pelo próprio AutoMapper. O compose já repassa `AUTOMAPPER_LICENSE_KEY` do
  seu shell. **Nunca commite a chave.**
- **A 14.0.0 (a última MIT) tem CVE**: [**CVE-2026-32933 / GHSA-rvv3-g6hj-g44x**](https://github.com/advisories/GHSA-rvv3-g6hj-g44x)
  (DoS por recursão sem limite, CVSS 7.5), corrigido só nas linhas comerciais (15.1.x e 16.1.1+; a 15.1.1 foi
  despublicada, use 15.1.3+). A 16.3.0 (a usada aqui) e a 15.1.4 corrigiram mais dois DoS ligados ao `MaxDepth`. A
  **17.0.0** (12/11/2026) mira o .NET 11 e removeu .NET 8 e 9
  ([releases](https://github.com/LuckyPennySoftware/AutoMapper/releases)). Ficar na 14 para fugir da licença significa
  ficar com um CVE aberto.
- **No Java**, o equivalente do AutoMapper é o **ModelMapper** (reflection, Apache 2.0); o MapStruct é o equivalente do
  Mapperly.

Se você tem AutoMapper hoje, o caminho de migração costuma ser: um `[Mapper]` por profile, `ProjectTo<T>()` vira um
método `IQueryable` gerado, e o `AssertConfigurationIsValid()` vira o `.editorconfig` com `RMG012 = error`.

### AutoMapper x Mapperly no mesmo app (peça 6)

A pergunta do público: **"o AutoMapper consome mais RAM?"**. A comparação justa é **no mesmo app, no mesmo runtime**:
a seção 12 mede RSS (ocioso e depois da carga), heap, bytes e nanossegundos por mapeamento com os dois. Os primeiros
números (smoke do CI, **modo AutoMapper**, 1000 iterações do showcase): **RSS 111 MiB, heap 5 MiB, 424 B/op,
~2,2 µs/op**. Os do k6 (mediana das rodadas 2 a 5, com carga): **Mapperly** 86 MiB ocioso, 173 MiB depois da carga, 312 B e 90 ns por
mapeamento; **AutoMapper** 89 MiB, 186 MiB, 424 B e 332 ns. Tabelas completas na seção 14.

## 12. Consumo de RAM: AutoMapper x Mapperly no mesmo app

Duas medições, com a **mesma fonte** nos dois repos.

### O que é medido

`GET /api/diagnostics/memory` — fotografia do processo:

```json
{"stack":"aspnetcore-10","mapper":"mapperly","rssBytes":123,"peakRssBytes":456,"heapUsedBytes":78,
 "heapCommittedBytes":90,"totalAllocatedBytes":1234,"gcCount":3,"uptimeMs":4567}
```

| Campo | .NET (este repo) | Java (repo irmão) |
|---|---|---|
| `rssBytes` / `peakRssBytes` | `VmRSS` / `VmHWM` de `/proc/self/status` (kB × 1024; fora do Linux: 0) | **mesma fonte** |
| `heapUsedBytes` | `GC.GetTotalMemory(false)` (bytes vivos agora; não `GCMemoryInfo.HeapSizeBytes`, que é da última coleta) | `MemoryMXBean...getUsed()` |
| `heapCommittedBytes` | `GC.GetGCMemoryInfo().TotalCommittedBytes` (da **última coleta**: 0 antes da primeira) | `...getCommitted()` |
| `totalAllocatedBytes` | `GC.GetTotalAllocatedBytes(false)` (acumulado desde o início) | `getTotalThreadAllocatedBytes()` |
| `gcCount` | `GC.CollectionCount(0)` (uma coleta gen1/gen2 também conta na gen0: = total de coletas) | soma dos `GarbageCollectorMXBean` |
| `uptimeMs` | agora − `Process.StartTime` | `RuntimeMXBean.getUptime()` |

`GET /api/diagnostics/mapping-cost?iterations=N` — o mapper **isolado**: mapeia o `CatalogEntry` do showcase →
`CatalogEntryView` (o mapeamento mais rico do post) N vezes **na thread da requisição**, depois de aquecer com
`min(N, 1000)` chamadas, e mede `GC.GetAllocatedBytesForCurrentThread()` e `Stopwatch`. Resposta:
`{"mapper":"mapperly","iterations":1000,"bytesPerOp":123.4,"nsPerOp":456.7,"checksum":7000}` (`checksum` = 7 × N prova
que o trabalho aconteceu). **Microbenchmark caseiro**, não BenchmarkDotNet: serve para ordem de grandeza e para
comparar AutoMapper x Mapperly **no mesmo runtime**.

### Como rodar as duas rodadas

O k6 grava a memória **ociosa** (no `setup`, antes de criar produtos), a memória **depois da carga** e o
`mapping-cost?iterations=100000` (no `teardown`) como métricas `Gauge` no summary JSON.

```bash
# Rodada padrão: Mapperly -> perf/results/summary-aspnetcore-10.json
docker compose down -v
docker compose up --build -d --wait mongo app
docker compose --profile perf run --rm k6

# Rodada de comparação: AutoMapper -> perf/results/summary-aspnetcore-10-automapper.json
docker compose down -v
APP_MAPPER=automapper docker compose up --build -d --wait mongo app
APP_MAPPER=automapper STACK=aspnetcore-10-automapper docker compose --profile perf run --rm k6
docker compose down -v
```

(O `APP_MAPPER` vai também no `run` para o compose não recriar o `app` com o mapper padrão. Confira com
`curl -s localhost:8082/health`.)

Os números ficam no summary:

```bash
jq '.metrics | with_entries(select(.key | startswith("mem_") or startswith("mapping_"))) | map_values(.values.value)' \
  perf/results/summary-aspnetcore-10.json perf/results/summary-aspnetcore-10-automapper.json
```

### Como ler

- **A comparação justa do "custo do AutoMapper" é AutoMapper x Mapperly no mesmo app .NET**: `mapping_bytes_per_op`,
  `mapping_ns_per_op`, `mem_idle_rss_bytes` e `mem_after_rss_bytes`. A diferença depois da carga mostra o efeito das
  alocações por requisição.
- **O modo Mapperly é "puro":** o AutoMapper fica registrado no container nos dois modos, mas o
  `AssertConfigurationIsValid()` do startup só roda no modo `automapper`. No modo `mapperly` ninguém resolve o
  `IMapper`/`IConfigurationProvider` (são criados sob demanda), então a configuração do AutoMapper (profiles,
  `TypeMap`s, árvores de expressão) nem é montada. A diferença de RSS ocioso entre os modos é o custo fixo do
  AutoMapper; a diferença depois da carga soma as alocações por mapeamento e a compilação lazy dos planos.
- **Entre stacks (.NET x Java)**, a RAM é dominada pelo **runtime** (CLR x JVM, heap, JIT, GC), não pelo mapper. Os
  números entram como contexto, sem vencedor.
- **Configuração de memória dos runtimes** (não mexemos, é conteúdo): com `mem_limit: 1g`, o .NET 10 usa **Server GC**
  no ASP.NET Core e, desde o .NET 9, o **DATAS** (adaptação dinâmica do tamanho do heap), ligado por padrão, que reduz o
  RSS do Server GC. A JVM 25 é *container-aware* e, sem configuração, usaria `MaxRAMPercentage=25` (~256 MB); o
  Dockerfile do repo Java sobe para 75% (~742 MiB). Cada app loga no startup o que decidiu. No CI (`cpus: "2"`,
  `mem_limit: 1g`; a linha do .NET é da Revisão 2, com o AutoMapper de padrão: heap e GC não dependem do mapper):

  ```text
  .NET: Memória: heap máximo disponível 768 MiB (TotalAvailableMemoryBytes), Server GC True, modo de latência Interactive, mapper automapper
  Java: Memory: max heap = 778502144 bytes (742 MiB), GC = [Copy, MarkSweepCompact], availableProcessors = 2
  ```

  O .NET sobe com Server GC mesmo com 2 CPUs; a JVM, com 1 GB de limite, não se considera "máquina servidor" e cai no
  **SerialGC** (uma thread de coleta), não no G1. Diferença de runtime, não de mapper, mas pesa na comparação de RAM e de latência.

### Resultados

Smoke do CI (Revisão 2, **modo AutoMapper**, `mapping-cost?iterations=1000`, container com `mem_limit: 1g`):

| Mapper | RSS | Heap usado | Bytes por mapeamento | Tempo por mapeamento |
|---|---|---|---|---|
| AutoMapper 16.3 | 111 MiB | 5 MiB | 424 B/op | ~2,2 µs/op (2168,2 ns) |
| Mapperly 4.3 (padrão) | 108 MiB (smoke do CI) | n/d | 312 B/op | ~0,8 µs/op |

Os números das rodadas do k6 (ocioso, depois da carga, `iterations=100000`, mediana das rodadas 2 a 5) para os dois modos estão na tabela da [seção 14](#14-performance-k6): Mapperly 86 MiB ocioso, 173 MiB depois da carga, 312 B e 90 ns por mapeamento; AutoMapper 89 MiB, 186 MiB, 424 B e 332 ns.

## 13. Testes

Pré-requisito: .NET 10 SDK.

```bash
dotnet test
```

Os testes ficam em [`tests/Lkd.Mapeamento.Tests`](tests/Lkd.Mapeamento.Tests) e sobem a API **inteira** com
`WebApplicationFactory<Program>` (o `Program.cs` real, com `ValidateOnBuild` **e o `AssertConfigurationIsValid` do
AutoMapper** ligados). As suítes HTTP de showcase, shapes, cards, PATCH e diagnóstico rodam **duas vezes**: com
`ApiFactory` (Mapperly, o padrão) e com `AutoMapperApiFactory` (`App:Mapper=automapper`): o mesmo JSON, byte a byte,
nos dois. O que encosta no Mongo sai do container e entra um repository em memória, cujo `GetCardsAsync` usa o
**mesmo** `CardsQuery` (`ProjectToCard` ou `ProjectTo`) sobre uma lista. Nenhum Mongo é necessário. Cobrem:

- **Peça 1:** showcase igual ao contrato (inclusive a ordem das chaves) e os trechos crus; cada regra direto nos dois
  mappers (achatar, enum ×3, total recalculado, data em pt-BR);
- **Peça 2:** os 3 shapes, desconhecido (`xml`, `CARD`, vazio) → 400 com `allowed`, shape checado **antes** do 404, o
  `MapperRegistry` (par registrado, não registrado → `InvalidOperationException`, `CanMap`), e o
  `IMapper.Map(obj, tipo, tipo)` do AutoMapper (par sem `CreateMap` → `AutoMapperMappingException`);
- **Peça 3:** 3 chaves, ordem por id, `limit`, rota `cards` vs `{id}`, a **MQL** gerada pelos dois mappers e a mesma
  projeção em memória;
- **Peça 4:** só `price`, `null` ignorado, `{}`, persistido, validação só do que veio (as 4 mensagens), 404, 401, e o
  `ApplyPatch` dos dois mappers (`decimal?` e `int?` nulos não zeram nada);
- **Peça 5:** os métodos gerados (`[GeneratedCode("Riok.Mapperly")]`, estáticos, Mapperly fora do runtime);
  `AssertConfigurationIsValid` nos profiles da API; um destino com `Color` sem origem →
  `AutoMapperConfigurationException`; parâmetro de construtor sem origem; `App:Mapper` inválido derruba o startup;
- **Peça 6:** `/health` com `mapper` (`mapperly` por padrão), `/api/diagnostics/memory` (campos inteiros, RSS > 0 no
  Linux, pico ≥ RSS), `/api/diagnostics/mapping-cost` (`checksum` 7 × N, `iterations` ajustado), leitura do
  `/proc/self/status` e o **singleton** do `IConfigurationProvider`;
- CRUD, API key, ProblemDetails com `correlationId`, escala do decimal, a factory subindo **sem `IMongoClient`** e
  Swagger/OpenAPI (incluindo a tag **Diagnostics**).

> O build da imagem Docker **não** roda os testes. O CI roda `dotnet test` e depois sobe o compose (com o padrão,
> Mapperly) e executa o [`scripts/smoke.sh`](scripts/smoke.sh) (idêntico ao do repo Java), que deixa um produto
> `KB-KEEP` gravado para o passo "Documento gravado no Mongo" mostrar o formato real.

## 14. Performance (k6)

O script [`perf/load.js`](perf/load.js) é **idêntico** nos repos Java e .NET (só muda o ambiente). O objetivo é medir o
**custo do mapeamento por requisição** e a **memória** do processo, não fazer benchmark definitivo:

1. **setup**: espera o `/health`, grava a memória **ociosa** e cria 50 produtos (com API key);
2. **cenário** `constant-vus`: 50 VUs por 30 s fazendo, a cada iteração:
   - `GET /api/products/{id}` (entidade → DTO);
   - `GET /api/products/{id}?shape=label` (tipo escolhido em **runtime**: registry à mão aqui, `ConversionService` lá);
   - `GET /api/products/cards?limit=50` (**projeção no banco**);
   - `GET /api/mapping/showcase` (grafo rico **sem banco**);
   - `PATCH /api/products/{id}` (atualização parcial + `update` no Mongo);
3. **teardown**: memória **depois da carga** e `mapping-cost?iterations=100000`;
4. **thresholds**: `p(95) < 250 ms` (`< 500 ms` em cards e PATCH) e menos de 1% de erros;
5. **handleSummary**: grava `perf/results/summary-<STACK>.json`.

Rodada padrão: `STACK=aspnetcore-10` (Mapperly). Rodada de comparação:
`APP_MAPPER=automapper STACK=aspnetcore-10-automapper` (passo a passo na seção 12). Como ler: **p(50)** é a
experiência típica; **p(95)/p(99)** mostram a cauda (GC, pool de threads, I/O). Rode cada uma **duas vezes**: a
primeira inclui warmup (JIT, tiered compilation, pool de conexões e, no AutoMapper, a compilação dos planos na primeira
chamada de cada par). `cpus: "2"` e `mem_limit: 1g` são iguais nos dois composes. O `textSummary` vem do jslib do k6,
então o container precisa de internet.

### Resultados

| Configuração | req/s | p50 | p95 | p99 | req/s (mín–máx) | p99 (mín–máx) |
|---|---|---|---|---|---|---|
| ASP.NET Core 10 + Mapperly | 13.681 | 2,5 ms | 7,6 ms | 38,2 ms | 13.250–13.861 | 34,5–39,2 ms |
| ASP.NET Core 10 + AutoMapper | 13.408 | 2,5 ms | 7,4 ms | 40,4 ms | 13.058–13.609 | 39,9–45,1 ms |

| Configuração | RSS ocioso | RSS depois da carga | pico de RSS | heap usado depois | bytes por mapeamento | ns por mapeamento |
|---|---|---|---|---|---|---|
| ASP.NET Core 10 + Mapperly | 86 MiB | 173 MiB | 180 MiB | 22 MiB | 312 B | 90 ns |
| ASP.NET Core 10 + AutoMapper | 89 MiB | 186 MiB | 188 MiB | 25 MiB | 424 B | 332 ns |

**Frio x quente** (frio = mediana das rodadas 2 a 5; quente = 2ª execução do k6 no mesmo container, uma medição só):

| Configuração | req/s frio | req/s quente | Variação |
|---|---|---|---|
| ASP.NET Core 10 + Mapperly | 13.681 | 17.532 | +28% |
| ASP.NET Core 10 + AutoMapper | 13.408 | 14.960 | +12% |

Mapperly x AutoMapper no **mesmo app** (mesmo runtime, mesmo GC): o AutoMapper aloca 424 B por mapeamento contra 312 B
(+36%), leva 332 ns contra 90 ns (~3,7x), e no app inteiro isso foi +3 MiB de RSS ocioso, +13 MiB depois da carga e ~2%
menos req/s. Diferença real, mas pequena perto do que o runtime pesa. Startup de ambas: `Server GC True`, 768 MiB de heap
disponível, e o `/health` e o log confirmando `mapper mapperly` / `mapper automapper`.

_Medido em 14/12/2026, Apple M5 (macOS 27.2.1), Docker 29.9.3 (VM de 10 CPUs e 7,7 GiB; cada app limitado a 2 CPUs e 1 GB), k6 v2.4.0, MongoDB 8. Mediana das rodadas 2 a 5 (a rodada 1 é warmup), cinco rodadas por configuração com a ordem alternada e `docker compose down -v` entre elas. Summaries em [`posts/04-mapeamento/perf/results`](https://github.com/LeaoSomogyi/lkd-java-vs-net-posts/tree/main/posts/04-mapeamento/perf/results) do repo central._

## 15. Estrutura de pastas

```text
lkd-mapeamento-4-net/
├── Lkd.Mapeamento.sln
├── .editorconfig                  # RMG012 (Mapperly: destino sem origem) = ERRO
├── Directory.Build.props          # TFM, nullable, implicit usings, metadados
├── Directory.Packages.props       # CPM: Riok.Mapperly 4.3.1, AutoMapper 16.3.0, MongoDB.Driver 3.14.1...
├── Dockerfile                     # multi-stage: sdk:10.0 -> aspnet:10.0, usuário não-root
├── docker-compose.yml             # mongo + app (App__Mapper, padrão mapperly) + k6 (STACK) no profile "perf"
├── perf/
│   ├── load.js                    # k6 (idêntico ao do repo Java), com as métricas de memória
│   └── results/                   # summary-<stack>.json (gerado)
├── scripts/
│   └── smoke.sh                   # smoke test do contrato (idêntico ao do repo Java)
├── src/
│   └── Lkd.Mapeamento.Api/
│       ├── Program.cs             # AddLkdMapping + AssertConfigurationIsValid + log de memória + pipeline
│       ├── Catalog/               # CatalogEntry, Supplier, Variant, StockStatus (domínio do showcase)
│       ├── Configuration/         # MappingConfiguration, JsonConfiguration, Mongo, OpenAPI, AppOptions
│       ├── Controllers/           # Products, Mapping (showcase), Diagnostics (peça 6), Health
│       ├── Domain/                # Product, ProductNotFoundException
│       ├── Dtos/                  # ProductResponse/Card/Label, CatalogEntryView, ProductPatch, Memory/MappingCost...
│       ├── Mapping/
│       │   ├── IProductMapping.cs # a interface da aplicação
│       │   ├── Mapperly/          # mappers gerados + MapperRegistry à mão + MapperlyProductMapping (padrão)
│       │   └── AutoMapper/        # ProductProfile, CatalogProfile, AutoMapperProductMapping (comparação)
│       ├── Repositories/          # IProductRepository (com GetCardsAsync) + Mongo (CardsQuery)
│       ├── Services/              # ProductService, CatalogService, MemoryDiagnostics
│       └── Web/                   # ApiKeyFilter, CorrelationId, GlobalExceptionHandler, ProblemDetails
└── tests/
    └── Lkd.Mapeamento.Tests/
        ├── Infrastructure/        # ApiFactory (Mapperly) + AutoMapperApiFactory, TestMappings, repo em memória
        ├── ShowcaseTests.cs                                # peça 1 (HTTP ×2 + unitários ×2)
        ├── ShapeTests.cs, MapperRegistryTests.cs           # peça 2
        ├── CardsTests.cs                                   # peça 3 (inclusive a MQL ×2)
        ├── PatchTests.cs                                   # peça 4
        ├── GeneratedCodeTests.cs, AutoMapperConfigurationTests.cs  # peça 5
        ├── DiagnosticsTests.cs                             # peça 6
        └── ProductsTests.cs, OpenApiTests.cs, MongoNotRequiredTests.cs
```

## 16. Licença

Distribuído sob a licença [MIT](LICENSE). © 2026 Leão Somogyi.
