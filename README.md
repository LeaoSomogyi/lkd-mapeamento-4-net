# lkd-mapeamento-4-net — Mapeamento de objetos no ASP.NET Core 10 (AutoMapper, com o Mapperly de baseline)

[![CI](https://github.com/LeaoSomogyi/lkd-mapeamento-4-net/actions/workflows/ci.yml/badge.svg)](https://github.com/LeaoSomogyi/lkd-mapeamento-4-net/actions/workflows/ci.yml)

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![C# 14](https://img.shields.io/badge/C%23-14-239120?logo=csharp&logoColor=white)
![ASP.NET Core 10](https://img.shields.io/badge/ASP.NET%20Core-10%20MVC%20%2B%20Controllers-512BD4)
![AutoMapper 16.3](https://img.shields.io/badge/AutoMapper-16.3.0-BE161E)
![Mapperly 4.3 (baseline)](https://img.shields.io/badge/Mapperly-4.3.1%20(baseline)-0A7BBB)
![MongoDB 8](https://img.shields.io/badge/MongoDB-8-47A248?logo=mongodb&logoColor=white)
![k6](https://img.shields.io/badge/k6-load%20test-7D64FF?logo=k6&logoColor=white)
![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)

Este repositório faz parte da série **"ASP.NET Core vs Spring Boot"** que publico no LinkedIn. A ideia **não** é eleger
um vencedor, e sim mostrar os pontos fortes de cada stack implementando **exatamente o mesmo contrato HTTP e o mesmo
comportamento** dos dois lados. Este é o **post #4: mapeamento de objetos**.

Até o post #3, entidade ⇄ DTO era mapeado **à mão**. Aqui cada lado usa o mapper que o seu público conhece:

- **Java:** o **MapStruct**, um annotation processor do `javac`: o mapper é **gerado em tempo de compilação** e erro de
  mapeamento quebra o build.
- **.NET (este repo):** o [**AutoMapper 16.3**](https://github.com/LuckyPennySoftware/AutoMapper), **convenção +
  expressões compiladas em runtime**: você descreve as regras em *profiles*, o `MapperConfiguration` monta e compila os
  planos no startup e o `IMapper` executa. É o mapper que quase todo projeto .NET já usou.

E para responder com número à pergunta que sempre aparece ("o AutoMapper consome muita RAM?"), o repo mantém o
[**Mapperly**](https://mapperly.riok.app) (source generator, código gerado no build, a versão 1 deste post) como
**baseline**: a mesma API, a mesma interface, trocando só `App:Mapper=mapperly`. A peça 6 mede os dois **no mesmo app**.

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
6. [O que o AutoMapper faz em runtime (e o que o Mapperly gera no build)](#6-o-que-o-automapper-faz-em-runtime-e-o-que-o-mapperly-gera-no-build)
7. [Quebre a configuração de propósito](#7-quebre-a-configuração-de-propósito)
8. [Pegadinhas](#8-pegadinhas)
9. [Lado a lado com o Spring Boot](#9-lado-a-lado-com-o-spring-boot)
10. [O que o .NET não tem pronto (e tudo bem)](#10-o-que-o-net-não-tem-pronto-e-tudo-bem)
11. [Licença e segurança do AutoMapper](#11-licença-e-segurança-do-automapper)
12. [Consumo de RAM](#12-consumo-de-ram)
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
   pela query string. **Os dois lados têm pronto**: `IMapper.Map(product, typeof(Product), shapeType)` aqui,
   `ConversionService.convert(product, shapeType)` no Spring. (No baseline Mapperly, um registry de ~40 linhas à mão.)
3. **Projeção no banco a partir do mapper** — `GET /api/products/cards`: `ProjectTo<ProductCard>(config)` vira um
   `Select` que o LINQ do driver do Mongo traduz para **`$project`**: só `_id`, `name` e `price` saem do banco.
   **Pronto aqui**, à mão no Spring.
4. **Atualização parcial** — `PATCH /api/products/{id}`: `Map(patch, product)` aplica o patch **sobre** a entidade
   existente e **ignora `null`** (`ForAllMembers(o => o.Condition(...))`).
5. **Erro de mapeamento detectado antes de rodar** — no MapStruct (e no Mapperly) isso é erro de **compilação**. No
   AutoMapper é `AssertConfigurationIsValid()`, que **você** precisa chamar: este repo chama no startup
   (`App:ValidateMappings`) e num teste.
6. **Consumo de RAM** — `GET /api/diagnostics/memory` (RSS, pico, heap, alocação total, coletas) e
   `GET /api/diagnostics/mapping-cost` (bytes e nanossegundos por mapeamento), medidos com **AutoMapper** e com
   **Mapperly** no mesmo app, e gravados pelo k6.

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
        AM["AutoMapper/ (padrão)<br/>ProductProfile · CatalogProfile<br/>IMapper (runtime)"]
        ML["Mapperly/ (baseline)<br/>ProductMapper · ProductPatchMapper<br/>CatalogEntryMapper (gerados no build)<br/>+ MapperRegistry à mão"]
    end

    DB[(MongoDB<br/>lkd.products)]

    Client --> EH --> CID --> MVC --> PC & MC & DC
    PC --> PS --> IR --> MR --> DB
    MC --> CS
    DC --> MD
    PC -. "?shape=" .-> IPM
    PS & CS & MD & MR -.-> IPM
    IPM -.-> AM
    IPM -. "App:Mapper=mapperly" .-> ML
```

`IProductMapping` é a interface **da aplicação** (`ToResponse`, `ToEntity`, `ApplyPatch`, `ToShape`, `ProjectToCard`,
`ToView`). Services, controllers e repository só conhecem ela; `App:Mapper` (env `App__Mapper`) escolhe a
implementação no startup: `automapper` (padrão) ou `mapperly`. Qualquer outro valor derruba o startup com uma mensagem
clara.

### Quando o mapper nasce

```mermaid
flowchart LR
    subgraph AUTO["AutoMapper (este repo, padrão)"]
        direction LR
        A1["ProductProfile.cs<br/>CreateMap / ForMember / ForCtorParam"] --> A2["dotnet build<br/>(compila o profile como<br/>código comum)"]
        A2 --> A3["STARTUP: MapperConfiguration<br/>lê os profiles por reflection<br/>e monta uma árvore de expressão<br/>por par de tipos"]
        A3 --> A4["1ª chamada de cada par<br/>(ou CompileMappings()):<br/>Expression.Compile()<br/>→ delegate em memória"]
        A4 --> A5["IMapper.Map&lt;T&gt;(obj)"]
    end

    subgraph MAPPERLY["Mapperly (baseline)"]
        direction LR
        M1["ProductMapper.cs<br/>[Mapper] static partial"] --> M2["dotnet build<br/>+ source generator"]
        M2 --> M3["ProductMapper.g.cs<br/>(C# comum)"]
        M3 --> M4["método estático:<br/>ProductMapper.ToResponse(p)"]
    end

    subgraph JAVA["MapStruct (repo irmão)"]
        direction LR
        J1["ProductMapper.java<br/>@Mapper interface"] --> J2["mvn compile<br/>+ annotation processor"]
        J2 --> J3["ProductMapperImpl.java"]
        J3 --> J4["bean do Spring"]
    end
```

A diferença que importa para o post: **onde o erro aparece e onde o custo fica**. No MapStruct e no Mapperly, o
mapper é código gerado no build (erro = build quebrado; custo em runtime ≈ código escrito à mão). No AutoMapper, o
mapper é **dado** (a configuração) que vira **código** no startup (erro = exceção na validação ou na primeira chamada;
a configuração e os delegates compilados ficam na memória do processo enquanto ele viver). A peça 6 mede quanto isso pesa.

### `GET /api/products/cards`: onde a projeção acontece

```mermaid
sequenceDiagram
    autonumber
    participant C as Cliente
    participant PC as ProductsController
    participant PS as ProductService
    participant R as MongoProductRepository
    participant AM as IProductMapping.ProjectToCard<br/>(AutoMapper: ProjectTo)
    participant D as LINQ do driver (LINQ3)
    participant M as MongoDB

    C->>PC: GET /api/products/cards?limit=50
    PC->>PS: GetCardsAsync(50)
    PS->>R: GetCardsAsync(clamp(50) = 50)
    R->>AM: collection.AsQueryable().OrderBy(Id).Take(50)
    AM-->>R: query.ProjectTo<ProductCard>(config)<br/>= Select(x => new ProductCard { Id, Price, Title = x.Name })
    R->>D: MongoQueryable.ToListAsync(query)
    D->>M: aggregate [ $sort {_id:1}, $limit 50, $project {_id, Price:"$price", Title:"$name"} ]
    M-->>D: só _id, name→Title, price (sku, stock e createdAt nem saem do banco)
    D-->>R: List<ProductCard>
    R-->>C: 200 [{"id","title","price"}, ...]
```

No Java, o passo 4 não existe: o MapStruct só mapeia objetos em memória. O repo irmão escreve a lista de campos à mão
(`Query.fields().include("name").include("price")`) e trava essa lista com um teste contra o `ProductCardMapper`.

## 3. Como rodar

**Pré-requisito: só Docker** (com Docker Compose v2). Não precisa ter o .NET SDK instalado para subir a aplicação.

```bash
docker compose up --build                      # AutoMapper (padrão)
APP_MAPPER=mapperly docker compose up --build  # baseline Mapperly (mesma API)
```

- API: <http://localhost:8082>
- **Swagger UI: <http://localhost:8082/swagger>** (documento OpenAPI em <http://localhost:8082/openapi/v1.json>)
- MongoDB: `localhost:27017` (se a porta estiver ocupada, por exemplo pelo compose do repo Java, use
  `MONGO_PORT=27018 docker compose up --build`)
- API key padrão: `lkd-demo-key` (troque com `API_KEY=minha-chave docker compose up --build`)
- No log do startup, sem chave de licença do AutoMapper, aparece **um warning** (é esperado; ver seção 11) e uma linha
  `Memória: heap máximo disponível ... MiB, Server GC True, ...` (ver seção 12).

> Sem Docker, com o .NET 10 SDK e um Mongo local: `dotnet run --project src/Lkd.Mapeamento.Api`
> (sobe em <http://localhost:8082> pelo `launchSettings.json`; `App__Mapper=mapperly dotnet run ...` para o baseline).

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
# {"status":"UP","stack":"aspnetcore-10","mapper":"automapper"}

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
curl -s "$BASE/api/products/$ID?shape=detail"  # idem, mas pelo IMapper.Map(obj, tipo, tipo)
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
# {"stack":"aspnetcore-10","mapper":"automapper","rssBytes":...,"peakRssBytes":...,"heapUsedBytes":...,
#  "heapCommittedBytes":...,"totalAllocatedBytes":...,"gcCount":...,"uptimeMs":...}
curl -s "$BASE/api/diagnostics/mapping-cost?iterations=100000"
# {"mapper":"automapper","iterations":100000,"bytesPerOp":...,"nsPerOp":...,"checksum":700000}
```

O [`scripts/smoke.sh`](scripts/smoke.sh) faz tudo isso (e confere cada resposta) — é o mesmo arquivo, byte a byte,
do repo Java: `BASE_URL=http://localhost:8082 ./scripts/smoke.sh`.

## 4. Tour pelo código

| Peça | Arquivo | O que faz |
|---|---|---|
| — | [`Mapping/IProductMapping.cs`](src/Lkd.Mapeamento.Api/Mapping/IProductMapping.cs) | A interface da aplicação; as duas implementações ficam atrás dela |
| — | [`Configuration/MappingConfiguration.cs`](src/Lkd.Mapeamento.Api/Configuration/MappingConfiguration.cs) | `AddAutoMapper(cfg => ...)` (sempre) + escolha por `App:Mapper` |
| 1 | [`Mapping/AutoMapper/CatalogProfile.cs`](src/Lkd.Mapeamento.Api/Mapping/AutoMapper/CatalogProfile.cs) | Todas as regras do showcase: `ForCtorParam`, `MapFrom`, `ConvertUsing` |
| 2/3/4 | [`Mapping/AutoMapper/ProductProfile.cs`](src/Lkd.Mapeamento.Api/Mapping/AutoMapper/ProductProfile.cs) | Os 3 shapes, `Product → ProductCard` (Map e ProjectTo), POST/PUT e o PATCH com `Condition` |
| 2/3 | [`Mapping/AutoMapper/AutoMapperProductMapping.cs`](src/Lkd.Mapeamento.Api/Mapping/AutoMapper/AutoMapperProductMapping.cs) | `IMapper.Map(obj, tipo, tipo)` e `ProjectTo<ProductCard>` |
| 5 | [`Program.cs`](src/Lkd.Mapeamento.Api/Program.cs) | `AssertConfigurationIsValid()` no startup (`App:ValidateMappings`) e o log de memória |
| 6 | [`Services/MemoryDiagnostics.cs`](src/Lkd.Mapeamento.Api/Services/MemoryDiagnostics.cs) · [`Controllers/DiagnosticsController.cs`](src/Lkd.Mapeamento.Api/Controllers/DiagnosticsController.cs) | `/proc/self/status`, `GC.*` e o microbenchmark do mapper |
| baseline | [`Mapping/Mapperly/`](src/Lkd.Mapeamento.Api/Mapping/Mapperly) | A versão 1: `ProductMapper`, `ProductPatchMapper`, `CatalogEntryMapper` (gerados), `MapperRegistry` (à mão), `MapperlyProductMapping` |
| baseline | [`.editorconfig`](.editorconfig) · [`Lkd.Mapeamento.Api.csproj`](src/Lkd.Mapeamento.Api/Lkd.Mapeamento.Api.csproj) | `RMG012` = erro de compilação; `EmitCompilerGeneratedFiles`; Mapperly com `ExcludeAssets="runtime"` |
| 2 | [`Controllers/ProductsController.cs`](src/Lkd.Mapeamento.Api/Controllers/ProductsController.cs) | Dicionário de shapes, 400 "Unknown shape" (antes do 404) e `mapping.ToShape(product, shapeType)` |
| 3 | [`Repositories/MongoProductRepository.cs`](src/Lkd.Mapeamento.Api/Repositories/MongoProductRepository.cs) | `CardsQuery` (`OrderBy` + `Take` + projeção do mapper) e `MongoQueryable.ToListAsync` |
| 4 | [`Dtos/ProductPatch.cs`](src/Lkd.Mapeamento.Api/Dtos/ProductPatch.cs) · [`Dtos/NotBlankIfPresentAttribute.cs`](src/Lkd.Mapeamento.Api/Dtos/NotBlankIfPresentAttribute.cs) | Corpo do PATCH e o "não pode ser em branco SE veio" |

## 5. Regra por regra

O showcase inteiro em [`CatalogProfile.cs`](src/Lkd.Mapeamento.Api/Mapping/AutoMapper/CatalogProfile.cs). A coluna do
MapStruct é a do [repo irmão](https://github.com/LeaoSomogyi/lkd-mapeamento-4-java); a do Mapperly é o baseline
([`CatalogEntryMapper.cs`](src/Lkd.Mapeamento.Api/Mapping/Mapperly/CatalogEntryMapper.cs)).

| Regra | AutoMapper 16 (este repo) | MapStruct (Java) | Mapperly (baseline) |
|---|---|---|---|
| mesmo nome (`id`, `sku`, `price`) | automático | automático | automático |
| renomear `name` → `title` | `.ForCtorParam(nameof(CatalogEntryView.Title), o => o.MapFrom(s => s.Name))` | `@Mapping(target = "title", source = "name")` | `[MapProperty(nameof(CatalogEntry.Name), nameof(CatalogEntryView.Title))]` |
| achatar `supplier.name` → `supplierName` (e `country`) | **automático por convenção** (vale também para parâmetro de construtor) | explícito: `@Mapping(target = "supplierName", source = "supplier.name")` | **automático por convenção** |
| enum → enum com nomes diferentes | `CreateMap<StockStatus, Availability>().ConvertUsing(s => ToAvailability(s))` + `ForCtorParam(nameof(...Availability), o => o.MapFrom(s => s.Status))` | `@ValueMapping(source = "LOW", target = "LOW_STOCK")` (×3) + `@Mapping(target = "availability", source = "status")` | `[MapEnumValue(StockStatus.Low, Availability.LowStock)]` (×3) + `[MapProperty]` |
| data → texto com formato explícito | `.ForCtorParam(nameof(...ReleaseDate), o => o.MapFrom(s => s.ReleaseDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)))` | `@Mapping(target = "releaseDate", dateFormat = "yyyy-MM-dd")` | `StringFormat = "yyyy-MM-dd"` |
| lista aninhada com renomeação | `CreateMap<Variant, VariantView>().ForCtorParam(nameof(VariantView.Color), o => o.MapFrom(s => s.ColorName))` | `VariantView toView(Variant v)` com `@Mapping(target = "color", source = "colorName")` | `ToVariantView(Variant)` com `[MapProperty]` |
| campo calculado (`totalStock`) | `.ForCtorParam(nameof(...TotalStock), o => o.MapFrom(s => s.Variants.Sum(v => v.Stock)))` | `qualifiedByName = "sumStock"` + `@Named("sumStock")` | `Use = nameof(SumStock)` |
| campo de origem ignorado (`internalCode`) | nada (a validação olha só o destino) | nada (`unmappedTargetPolicy` só olha o destino) | nada (`RequiredMappingStrategy.Target`) |

O profile completo, do jeito que está no arquivo:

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

Quatro observações que viram conteúdo:

- **`ForCtorParam`, não `ForMember`.** O `CatalogEntryView` é record **posicional**: o AutoMapper o constrói pelo
  construtor, e o nome do parâmetro é comparado **exatamente** (`"Title"`, com maiúscula, num record posicional). Por
  isso `nameof`: `ForCtorParam("title", ...)` (minúsculo) não acha o parâmetro.
- **O `MapFrom` é uma lambda de verdade** (`s => s.Variants.Sum(v => v.Stock)`): é onde o AutoMapper brilha. No
  MapStruct seria um `@Named` + `qualifiedByName`; no Mapperly, um método referenciado por `Use`.
- **Enum sem `ConvertUsing` é pegadinha**: o AutoMapper casa enum por **nome** e, sem nome igual, pelo **valor
  numérico**. `Available = 0 → InStock = 0` funciona por coincidência, até alguém reordenar um dos enums. E o
  `ConvertUsing` recebe uma `Expression`: `switch` expression não é permitido em árvore de expressão (CS8514), por isso
  a tabela fica num método.
- **O achatamento por convenção** é igual no AutoMapper e no Mapperly (o MapStruct quer que você diga). A diferença é
  quando você descobre que a convenção não achou a origem: no Mapperly, no build; no AutoMapper, no
  `AssertConfigurationIsValid()`.

## 6. O que o AutoMapper faz em runtime (e o que o Mapperly gera no build)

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
`AutoMapperMappingException`)_:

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

O ponto sutil (conferido no código-fonte do AutoMapper 16.3, `TypeMapPlanBuilder`): a condição recebe o valor da
**origem** só quando o tipo do parâmetro da condição aceita esse tipo. Com `ForAllMembers` ele é `object`, e o
`decimal?` chega como `null`. Com uma `Condition` **por membro** (`ForMember(d => d.Price, ...)`, onde o membro é
`decimal`), ele chega **já convertido** para o tipo do destino: `null` vira `0` e o PATCH zera o preço. O teste
`PatchMappingTests.ApplyPatch_null_decimal_does_not_zero_the_price` roda nos dois mappers e trava isso.

### O contraste: o Mapperly gera o mesmo plano como C# no build

O baseline Mapperly (versão 1 deste post, validada no CI) **gera arquivo**. Com `EmitCompilerGeneratedFiles=true` no
`.csproj`, depois de um `dotnet build` ele fica em
`src/Lkd.Mapeamento.Api/obj/<Configuration>/net10.0/generated/Riok.Mapperly/Riok.Mapperly.MapperGenerator/`. O
`ApplyPatch`, exatamente como o Mapperly 4.3.1 o gerou no CI (o namespace agora é `...Mapping.Mapperly`):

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

Mesmo resultado, momento diferente: o do Mapperly existe **antes** do processo subir (e dá para ler, depurar e
revisar no PR); o do AutoMapper nasce **dentro** do processo, a partir dos profiles.

### A projeção (peça 3) nos dois

`ProjectTo<ProductCard>(config)` monta um `Queryable.Select(x => new ProductCard { ... })` a partir do **mesmo**
`CreateMap<Product, ProductCard>()` usado no `Map` (a projeção é calculada uma vez e cacheada). O Mapperly gera o
equivalente como código (copiado do CI):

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

A consulta que o driver monta (o `ToString()` do `IQueryable`, sem conectar no banco; teste
`CardsProjectionTests.Projection_becomes_a_project_stage_in_mongo`, que roda nos **dois** mappers e confere o
`$project` com `$name`; formato aproximado):

```text
lkd.products.Aggregate([{ "$sort" : { "_id" : 1 } }, { "$limit" : 10 },
  { "$project" : { "_id" : "$_id", "Title" : "$name", "Price" : "$price" } }])
```

> O nome do campo de **saída** do `$project` é o da propriedade C# (`Title`), porque o driver monta um class map
> para o `ProductCard` só para ler o resultado de volta. O JSON da API continua `title` (camelCase do STJ).

## 7. Quebre a configuração de propósito

No MapStruct, esquecer um campo **não compila**. No AutoMapper, **compila**: o erro só aparece se alguém validar a
configuração. Faça o teste:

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

2. `dotnet build`: **compila** (com o Mapperly no projeto, o build quebra com `RMG012`, ver abaixo; para ver só o
   AutoMapper, comente o `dotnet_diagnostic.RMG012.severity = error` do `.editorconfig`).
3. `dotnet test`: `AutoMapperConfigurationTests.Profiles_of_the_api_are_valid` falha. E a aplicação **não sobe**, porque
   o `Program.cs` chama `AssertConfigurationIsValid()` no startup. A mensagem _(formato do AutoMapper 16.3, conferido no
   código-fonte de `AutoMapperConfigurationException`)_:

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

4. Agora rode com `App__ValidateMappings=false`: a aplicação **sobe**, e `color` sai `""` em produção, em silêncio.
   É exatamente isso que o `unmappedTargetPolicy = ERROR` do MapStruct impede em tempo de compilação.

O teste `Destination_member_without_source_is_reported_by_the_validation_not_by_the_compiler` faz esse experimento
dentro da suíte (um destino com `Color` sem origem → `AutoMapperConfigurationException` com `Color` na mensagem). Uma
variação: um **parâmetro de construtor** sem origem num record posicional. Aí o erro pode sair já na **montagem** da
configuração (o AutoMapper tenta todos os construtores, inclusive o de cópia protegido do record), também como
`AutoMapperConfigurationException`.

**No baseline Mapperly**, o mesmo experimento quebra o **build**: `error RMG012: The member Color on the mapping target
type Lkd.Mapeamento.Api.Dtos.CatalogEntryView was not found on the mapping source type
Lkd.Mapeamento.Api.Catalog.CatalogEntry` (o `.editorconfig` transforma o warning em erro; com o parâmetro novo no
record posicional é `RMG013`, erro por padrão). **No Java**: `error: Unmapped target property: "color".`

## 8. Pegadinhas

### AutoMapper

1. **A validação não é automática.** Sem `AssertConfigurationIsValid()` (num teste e/ou no startup), um campo novo no
   DTO sai com o valor default e ninguém percebe. Este repo chama nos dois lugares.
2. **`Condition` no PATCH: `ForAllMembers` (`object`) vs. `ForMember` (tipo do destino).** Na condição por membro, o
   `decimal?` nulo já chega convertido para `0` e o PATCH zera o preço (seção 6). Plano B que também funciona:
   `ForMember(d => d.Price, o => { o.PreCondition(s => s.Price.HasValue); o.MapFrom(s => s.Price!.Value); })`.
3. **`ForAllMembers` devolve `void`**: precisa ser a **última** chamada da cadeia (os `Ignore` de `Id`/`CreatedAt` vêm antes
   e continuam valendo).
4. **Record posicional = `ForCtorParam` com o nome exato do parâmetro** (`nameof`). Propriedades que casam com
   parâmetro do construtor não são reatribuídas depois da construção num objeto novo.
5. **Enum por valor numérico** quando os nomes não batem (seção 5) e **`switch` não cabe no `ConvertUsing`** (Expression).
6. **`MapperConfiguration` por requisição** recompila os planos a cada chamada e é a pegadinha de memória clássica
   (seção 12). O `AddAutoMapper` registra a configuração como singleton; um teste confere que dois escopos usam o mesmo
   `IConfigurationProvider`.
7. **`Map<List<ProductCard>>(produtos)` não é projeção**: traz o documento inteiro do banco e mapeia em memória. O que
   vira `$project` é o `ProjectTo` (seção 12).
8. **Licença**: sem chave, um warning no log (seção 11). Não é erro, não muda comportamento. Nos testes, o warning é
   filtrado (`AddFilter("LuckyPennySoftware.AutoMapper.License", LogLevel.None)`); na API, não (é conteúdo).

### Mapperly (baseline) e o resto

9. **`DateOnly` → `string` sem formato** depende da cultura (`15/12/2026` em pt-BR; `12/15/2026` na invariante do
   container). Nos dois mappers o formato é explícito; o teste roda em pt-BR.
10. **`[RegularExpression]` aceita `""`**: o "não pode ser em branco SE veio" do PATCH é um atributo próprio,
    [`[NotBlankIfPresent]`](src/Lkd.Mapeamento.Api/Dtos/NotBlankIfPresentAttribute.cs).
11. **Mapperly: `string?` → `string` vira `x.Id ?? ""`**, que o LINQ do driver não traduz quando o `_id` é ObjectId; a
    saída foi um método inlinável (`ObjectIdOf`, `Use = nameof(...)`). **Diagnósticos `RMG` são warnings por padrão**:
    o `.editorconfig` (copiado também para dentro do build do Docker) os transforma em erro.
12. **`ToListAsync` ambíguo no .NET 10** (`System.Linq.AsyncEnumerable` x driver): `MongoQueryable.ToListAsync(query, ct)`
    na forma estática.
13. **`?shape=` vazio vira `null` no model binding**: o controller confere a query string crua para devolver 400.
14. **Acentos e enum no JSON** (lição do post #3): encoder `UnicodeRanges.All` e `JsonStringEnumConverter(SnakeCaseUpper)`.
15. Lições dos posts #1 a #3 já aplicadas: `OpenApiSecuritySchemeReference` com `context.Document`, números sem
    `["integer","string"]`, `[ProducesResponseType]` 201/204, `Examples`, `ValidateOnBuild`. A diferença intencional
    continua: POST/PATCH **sem chave** e com **corpo inválido** dá **400** aqui e **401** no Spring.

## 9. Lado a lado com o Spring Boot

| Conceito | AutoMapper 16 (.NET, este repo) | MapStruct (Java) | Mapperly (.NET, baseline) |
|---|---|---|---|
| Quando o mapper nasce | **runtime** (startup: profiles → expressões compiladas) | compile-time (`javac`) | compile-time (Roslyn) |
| Declarar | `class XProfile : Profile` + `CreateMap<A, B>()` | `@Mapper interface` | `[Mapper] static partial class` |
| Configuração compartilhada | `cfg.AddProfile<...>()` / opções do `IMapperConfigurationExpression` | `@MapperConfig` | propriedades do `[Mapper]` |
| Renomear | `ForMember(d => d.Y, o => o.MapFrom(s => s.X))` / `ForCtorParam` | `@Mapping(source = "x", target = "y")` | `[MapProperty]` |
| Achatar | convenção (`SupplierName`) | `@Mapping(source = "supplier.name", ...)` | convenção |
| Ignorar destino | `ForMember(d => d.Id, o => o.Ignore())` | `@Mapping(target = "id", ignore = true)` | `[MapperIgnoreTarget]` |
| Enum → enum | `ConvertUsing(...)` (padrão: por nome, depois por valor) | `@ValueMapping` | `[MapEnumValue]` |
| Lógica própria num campo | `MapFrom(s => ...)` (lambda) | `qualifiedByName` / `expression = "java(...)"` | `Use = nameof(...)` / `[MapPropertyFromSource]` |
| Atualizar objeto existente | `mapper.Map(src, dest)` | `@MappingTarget` | método `void` com o destino como 2º parâmetro |
| Ignorar `null` no update | `ForAllMembers(o => o.Condition((s, d, m) => m != null))` | `NullValuePropertyMappingStrategy.IGNORE` | `AllowNullPropertyAssignment = false` |
| Destino sem origem = erro | `AssertConfigurationIsValid()` (**você chama**) | `unmappedTargetPolicy = ERROR` (**build**) | `RMG012` como erro (**build**) |
| Integração com DI | `AddAutoMapper(...)` (`IMapper` transient, config singleton) | `componentModel = "spring"` | classe estática (sem DI) |
| Conversão escolhida em runtime | **`IMapper.Map(obj, tipo, tipo)`** (pronto) | **`ConversionService`** (pronto) | à mão (`MapperRegistry`) |
| Projeção para consulta | **`ProjectTo<T>(config)`** (pronto) | não tem (lista de campos à mão) | **`IQueryable<T>` gerado** |
| Antes/depois | `BeforeMap` / `AfterMap` | `@BeforeMapping` / `@AfterMapping` | não tem |
| Equivalente "por reflection" | é ele | ModelMapper | — |

**A peça 2 vira "os dois têm pronto".** O `IMapper` do AutoMapper é o `ConversionService` do .NET:

```csharp
// AutoMapper (este repo)                                  // Spring (repo irmão)
mapper.Map(product, typeof(Product), shapeType);           // conversionService.convert(product, shapeType);
```

O `MapperRegistry` à mão continua existindo só no modo Mapperly, para mostrar o que o AutoMapper resolve.

## 10. O que o .NET não tem pronto (e tudo bem)

**Validação do mapeamento em tempo de compilação, com o AutoMapper.** No Spring, com `unmappedTargetPolicy =
ReportingPolicy.ERROR`, um campo de destino sem origem quebra o `mvn compile`: não existe "mapper inválido rodando". No
AutoMapper, a configuração é **dado** lido no runtime, e só é validada se **você** chamar
`AssertConfigurationIsValid()`. Aqui são duas linhas escritas à mão:

```csharp
// Program.cs — no startup (App:ValidateMappings, padrão true): o app nem sobe com configuração inválida
app.Services.GetRequiredService<IMapper>().ConfigurationProvider.AssertConfigurationIsValid();

// AutoMapperConfigurationTests.cs — o jeito que a documentação do AutoMapper recomenda
TestMappings.Configuration.AssertConfigurationIsValid();
```

Em troca, o AutoMapper entrega flexibilidade de runtime (configuração montada por código, `MapFrom` com qualquer lambda,
`IMapper.Map` com tipo escolhido na hora) que um gerador de código não tem. E, se o que você quer é o erro no build,
o .NET também tem: é o Mapperly (o baseline deste repo, com `RMG012` como erro).

> E o contrário: o **MapStruct não gera projeção**. O repo Java escreve `Query.fields().include("name").include("price")`
> à mão, alinhado com o `ProductCardMapper`, e um teste trava os dois juntos. Aqui é o `ProjectTo<ProductCard>`. Veja
> "O que o Spring não tem pronto (e tudo bem)" no [repo irmão](https://github.com/LeaoSomogyi/lkd-mapeamento-4-java).

## 11. Licença e segurança do AutoMapper

Fatos conferidos em 14/12/2026:

- **Licença dual desde a versão 15** (2025): RPL 1.5 + licença comercial. A biblioteca é mantida pela
  LuckyPennySoftware (Jimmy Bogard). Cobrar pelo trabalho é direito do mantenedor; o post só mostra como fica o uso.
- **Sem chave**, o AutoMapper **funciona igual** e registra **um warning** no startup, na categoria
  `LuckyPennySoftware.AutoMapper.License` (texto conferido no código-fonte da 16.3.0, `LicenseValidator`):

  ```text
  warn: LuckyPennySoftware.AutoMapper.License[0] You do not have a valid license key for the Lucky Penny software
  AutoMapper. This is allowed for development and testing scenarios. If you are running in production you are required
  to have a licensed version. Please visit https://luckypennysoftware.com to obtain a valid license.
  ```

  A validação roda numa thread própria e **só loga**: não bloqueia nenhum mapeamento. Repare no que a mensagem diz: uso
  em produção exige licença. Este é um repo de estudo.
- **Com chave**: `AutoMapper:LicenseKey` na configuração (este repo repassa para `cfg.LicenseKey`) ou a variável de
  ambiente **`AUTOMAPPER_LICENSE_KEY`** (ou `LUCKYPENNY_LICENSE_KEY`, compartilhada entre produtos da LuckyPenny), lida
  pelo próprio AutoMapper. O compose já repassa `AUTOMAPPER_LICENSE_KEY` do seu shell. **Nunca commite a chave.**
- **Por que a 16.3.0** (05/11/2026): é a última linha com `net10.0` garantido e **todas** as correções de segurança. A
  **14.0.0** (a última MIT) é afetada pelo [**CVE-2026-32933 / GHSA-rvv3-g6hj-g44x**](https://github.com/advisories/GHSA-rvv3-g6hj-g44x)
  (DoS por recursão sem limite, CVSS 7.5), corrigido só nas linhas comerciais (15.1.x e 16.1.1+; a 15.1.1 foi
  despublicada, use 15.1.3+). A 16.3.0 e a 15.1.4 corrigiram mais dois DoS ligados ao `MaxDepth`. A **17.0.0**
  (12/11/2026) mira o .NET 11 e removeu .NET 8 e 9 ([releases](https://github.com/LuckyPennySoftware/AutoMapper/releases)).
- **Ficar na 14 para fugir da licença** significa ficar com um CVE aberto. A alternativa MIT que cobre o caso comum é
  um gerador de compile-time (o Mapperly, baseline deste repo).
- **No Java**, o equivalente do AutoMapper é o **ModelMapper** (reflection, Apache 2.0); o MapStruct é o equivalente do
  Mapperly.

## 12. Consumo de RAM

A pergunta do público: **"o AutoMapper consome muita RAM?"**. Duas medições, com a **mesma fonte** nos dois repos.

### O que é medido

`GET /api/diagnostics/memory` — fotografia do processo:

```json
{"stack":"aspnetcore-10","mapper":"automapper","rssBytes":123,"peakRssBytes":456,"heapUsedBytes":78,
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
`{"mapper":"automapper","iterations":1000,"bytesPerOp":123.4,"nsPerOp":456.7,"checksum":7000}` (`checksum` = 7 × N prova
que o trabalho aconteceu). **Microbenchmark caseiro**, não BenchmarkDotNet: serve para ordem de grandeza e para
comparar AutoMapper x Mapperly **no mesmo runtime**.

### Como rodar as duas rodadas

O k6 grava a memória **ociosa** (no `setup`, antes de criar produtos), a memória **depois da carga** e o
`mapping-cost?iterations=100000` (no `teardown`) como métricas `Gauge` no summary JSON.

```bash
# Rodada 1: AutoMapper (padrão) -> perf/results/summary-aspnetcore-10.json
docker compose down -v
docker compose up --build -d --wait mongo app
docker compose --profile perf run --rm k6

# Rodada 2: Mapperly (baseline) -> perf/results/summary-aspnetcore-10-mapperly.json
docker compose down -v
APP_MAPPER=mapperly docker compose up --build -d --wait mongo app
APP_MAPPER=mapperly STACK=aspnetcore-10-mapperly docker compose --profile perf run --rm k6
docker compose down -v
```

(O `APP_MAPPER` vai também no `run` para o compose não recriar o `app` com o mapper padrão. Confira com
`curl -s localhost:8082/health`.)

Os números ficam no summary:

```bash
jq '.metrics | with_entries(select(.key | startswith("mem_") or startswith("mapping_"))) | map_values(.values.value)' \
  perf/results/summary-aspnetcore-10.json perf/results/summary-aspnetcore-10-mapperly.json
```

### Como ler

- **A comparação justa do "custo do AutoMapper" é AutoMapper x Mapperly no mesmo app .NET**: `mapping_bytes_per_op`,
  `mapping_ns_per_op`, `mem_idle_rss_bytes` e `mem_after_rss_bytes`. A diferença de RSS ocioso mostra o que a
  configuração (profiles, `TypeMap`s, delegates compilados) e a própria biblioteca custam; a diferença depois da carga
  mostra o efeito das alocações por requisição.
- **Entre stacks (.NET x Java)**, a RAM é dominada pelo **runtime** (CLR x JVM, heap, JIT, GC), não pelo mapper. Os
  números entram como contexto, sem vencedor.
- **Configuração de memória dos runtimes** (não mexemos, é conteúdo): com `mem_limit: 1g`, o .NET 10 usa **Server GC**
  no ASP.NET Core e, desde o .NET 9, o **DATAS** (adaptação dinâmica do tamanho do heap), ligado por padrão, que reduz o
  RSS do Server GC. A JVM 25 é *container-aware* e, sem configuração, usaria `MaxRAMPercentage=25` (~256 MB); o
  Dockerfile do repo Java sobe para 75% (~742 MiB). Cada app loga no startup o que decidiu. No CI (`cpus: "2"`,
  `mem_limit: 1g`):

  ```text
  .NET: Memória: heap máximo disponível 768 MiB (TotalAvailableMemoryBytes), Server GC True, modo de latência Interactive, mapper automapper
  Java: Memory: max heap = 778502144 bytes (742 MiB), GC = [Copy, MarkSweepCompact], availableProcessors = 2
  ```

  O .NET sobe com Server GC mesmo com 2 CPUs; a JVM, com 1 GB de limite, não se considera "máquina servidor" e cai no
  **SerialGC** (uma thread de coleta), não no G1. Diferença de runtime, não de mapper, mas pesa na comparação de RAM e de latência.

### Duas pegadinhas de RAM com AutoMapper

1. **`MapperConfiguration` por requisição** (ou `IMapper` registrado com uma configuração nova a cada resolução):
   cada instância relê os profiles e recompila os planos. É CPU e memória jogadas fora a cada chamada, e a origem de
   muita reclamação de "o AutoMapper vaza memória". O `AddAutoMapper` registra o `IConfigurationProvider` como
   **singleton** (o `IMapper` transient é só um invólucro leve); o teste
   `AutoMapperRegistrationTests.Two_requests_share_the_same_configuration_provider` confere.
2. **`Map` sobre a entidade inteira em vez de `ProjectTo`**: `mapper.Map<List<ProductCard>>(await collection.Find(...).ToListAsync())`
   traz o documento **inteiro** do banco (todos os campos, para todos os itens) e só depois joga fora o que o card não
   usa. O `ProjectTo<ProductCard>` vira `$project` e só `_id`, `name` e `price` atravessam a rede e o heap. Carregar a
   entidade inteira para mapear 3 campos é a outra metade das reclamações.

### Resultados

_(preenchido após a validação local)_

## 13. Testes

Pré-requisito: .NET 10 SDK.

```bash
dotnet test
```

Os testes ficam em [`tests/Lkd.Mapeamento.Tests`](tests/Lkd.Mapeamento.Tests) e sobem a API **inteira** com
`WebApplicationFactory<Program>` (o `Program.cs` real, com `ValidateOnBuild` **e o `AssertConfigurationIsValid` do
AutoMapper** ligados). As suítes HTTP de showcase, shapes, cards, PATCH e diagnóstico rodam **duas vezes**: com
`ApiFactory` (AutoMapper) e com `MapperlyApiFactory` (`App:Mapper=mapperly`): o mesmo JSON, byte a byte, nos dois. O
que encosta no Mongo sai do container e entra um repository em memória, cujo `GetCardsAsync` usa o **mesmo**
`CardsQuery` (`ProjectTo` ou `ProjectToCard`) sobre uma lista. Nenhum Mongo é necessário. Cobrem:

- **Peça 1:** showcase igual ao contrato (inclusive a ordem das chaves) e os trechos crus; cada regra direto nos dois
  mappers (achatar, enum ×3, total recalculado, data em pt-BR);
- **Peça 2:** os 3 shapes, desconhecido (`xml`, `CARD`, vazio) → 400 com `allowed`, shape checado **antes** do 404,
  `IMapper.Map(obj, tipo, tipo)`, par sem `CreateMap` → `AutoMapperMappingException`, e o `MapperRegistry` do baseline;
- **Peça 3:** 3 chaves, ordem por id, `limit`, rota `cards` vs `{id}`, a **MQL** gerada pelos dois mappers e a mesma
  projeção em memória;
- **Peça 4:** só `price`, `null` ignorado, `{}`, persistido, validação só do que veio (as 4 mensagens), 404, 401, e o
  `ApplyPatch` dos dois mappers (`decimal?` e `int?` nulos não zeram nada);
- **Peça 5:** `AssertConfigurationIsValid` nos profiles da API; um destino com `Color` sem origem →
  `AutoMapperConfigurationException`; parâmetro de construtor sem origem; `App:Mapper` inválido derruba o startup; e,
  no baseline, os métodos gerados (`[GeneratedCode("Riok.Mapperly")]`, estáticos, Mapperly fora do runtime);
- **Peça 6:** `/health` com `mapper`, `/api/diagnostics/memory` (campos inteiros, RSS > 0 no Linux, pico ≥ RSS),
  `/api/diagnostics/mapping-cost` (`checksum` 7 × N, `iterations` ajustado), leitura do `/proc/self/status` e o
  **singleton** do `IConfigurationProvider`;
- CRUD, API key, ProblemDetails com `correlationId`, escala do decimal, a factory subindo **sem `IMongoClient`** e
  Swagger/OpenAPI (incluindo a tag **Diagnostics**).

> O build da imagem Docker **não** roda os testes. O CI roda `dotnet test` e depois sobe o compose e executa o
> [`scripts/smoke.sh`](scripts/smoke.sh) (idêntico ao do repo Java), que deixa um produto `KB-KEEP` gravado para o
> passo "Documento gravado no Mongo" mostrar o formato real.

## 14. Performance (k6)

O script [`perf/load.js`](perf/load.js) é **idêntico** nos repos Java e .NET (só muda o ambiente). O objetivo é medir o
**custo do mapeamento por requisição** e a **memória** do processo, não fazer benchmark definitivo:

1. **setup**: espera o `/health`, grava a memória **ociosa** e cria 50 produtos (com API key);
2. **cenário** `constant-vus`: 50 VUs por 30 s fazendo, a cada iteração:
   - `GET /api/products/{id}` (entidade → DTO);
   - `GET /api/products/{id}?shape=label` (tipo escolhido em **runtime**: `IMapper.Map` aqui, `ConversionService` lá);
   - `GET /api/products/cards?limit=50` (**projeção no banco**);
   - `GET /api/mapping/showcase` (grafo rico **sem banco**);
   - `PATCH /api/products/{id}` (atualização parcial + `update` no Mongo);
3. **teardown**: memória **depois da carga** e `mapping-cost?iterations=100000`;
4. **thresholds**: `p(95) < 250 ms` (`< 500 ms` em cards e PATCH) e menos de 1% de erros;
5. **handleSummary**: grava `perf/results/summary-<STACK>.json`.

Rode as duas rodadas da seção 12 (AutoMapper e Mapperly). Como ler: **p(50)** é a experiência típica;
**p(95)/p(99)** mostram a cauda (GC, pool de threads, I/O). Rode cada uma **duas vezes**: a primeira inclui warmup (JIT,
tiered compilation, pool de conexões e, no AutoMapper, a compilação dos planos na primeira chamada de cada par).
`cpus: "2"` e `mem_limit: 1g` são iguais nos dois composes. O `textSummary` vem do jslib do k6, então o container
precisa de internet.

### Resultados

_(preenchido após a validação local)_

## 15. Estrutura de pastas

```text
lkd-mapeamento-4-net/
├── Lkd.Mapeamento.sln
├── .editorconfig                  # RMG012 (Mapperly: destino sem origem) = ERRO
├── Directory.Build.props          # TFM, nullable, implicit usings, metadados
├── Directory.Packages.props       # CPM: AutoMapper 16.3.0, Riok.Mapperly 4.3.1, MongoDB.Driver 3.14.1...
├── Dockerfile                     # multi-stage: sdk:10.0 -> aspnet:10.0, usuário não-root
├── docker-compose.yml             # mongo + app (App__Mapper) + k6 (STACK) no profile "perf"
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
│       │   ├── AutoMapper/        # ProductProfile, CatalogProfile, AutoMapperProductMapping (padrão)
│       │   └── Mapperly/          # mappers gerados + MapperRegistry à mão + MapperlyProductMapping (baseline)
│       ├── Repositories/          # IProductRepository (com GetCardsAsync) + Mongo (CardsQuery)
│       ├── Services/              # ProductService, CatalogService, MemoryDiagnostics
│       └── Web/                   # ApiKeyFilter, CorrelationId, GlobalExceptionHandler, ProblemDetails
└── tests/
    └── Lkd.Mapeamento.Tests/
        ├── Infrastructure/        # ApiFactory (AutoMapper) + MapperlyApiFactory, TestMappings, repo em memória
        ├── ShowcaseTests.cs                                # peça 1 (HTTP ×2 + unitários ×2)
        ├── ShapeTests.cs, MapperRegistryTests.cs           # peça 2
        ├── CardsTests.cs                                   # peça 3 (inclusive a MQL ×2)
        ├── PatchTests.cs                                   # peça 4
        ├── AutoMapperConfigurationTests.cs, GeneratedCodeTests.cs  # peça 5
        ├── DiagnosticsTests.cs                             # peça 6
        └── ProductsTests.cs, OpenApiTests.cs, MongoNotRequiredTests.cs
```

## 16. Licença

Distribuído sob a licença [MIT](LICENSE). © 2026 Leão Somogyi.
