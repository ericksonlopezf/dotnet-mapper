# Architecture & AST Diagrams: `EricksonLopez.Mapper`

> **AST-Grounded Specification (`FEAT025`)**: Every node, edge, contract, and diagnostic in the six Mermaid 12 diagrams below maps directly to real types and pipelines in `src/` and [`docs/showcase/api-inventory.md`](showcase/api-inventory.md).
> For Clean Architecture, CQRS, and Vertical Slice usage guidance, see [`docs/architecture-guide.md`](architecture-guide.md) and [`docs/showcase/functional-map.md`](showcase/functional-map.md).

---

## 1. Package & Layer Topology (`flowchart TD`)

```mermaid
flowchart TD
    Consumer["Consumer App (.NET 10 / Native AOT)"]
    Umbrella["EricksonLopez.Mapper (Metapackage net10.0)"]
    Abstractions["EricksonLopez.Mapper.Abstractions (net10.0)"]
    Generator["EricksonLopez.Mapper.Generator (Roslyn Analyzer netstandard2.0)"]
    Analyzers["EricksonLopez.Mapper.Analyzers (Roslyn Analyzer netstandard2.0)"]
    DomainPrimitives["EricksonLopez.Mapper.DomainPrimitives (net10.0)"]
    ResultExt["EricksonLopez.Mapper.Result (net10.0)"]
    MapsterBridge["EricksonLopez.Mapper.Mapster (net10.0 Non-AOT)"]
    DepDP["EricksonLopez.DomainPrimitives.Abstractions"]
    DepRes["EricksonLopez.Result"]
    DepMapster["Mapster"]

    Consumer --> Umbrella
    Consumer --> DomainPrimitives
    Consumer --> ResultExt
    Consumer --> MapsterBridge

    Umbrella --> Abstractions
    Umbrella -. "OutputItemType=Analyzer" .-> Generator
    Umbrella -. "OutputItemType=Analyzer" .-> Analyzers

    DomainPrimitives --> Abstractions
    DomainPrimitives --> DepDP
    ResultExt --> Abstractions
    ResultExt --> DepRes
    MapsterBridge --> Abstractions
    MapsterBridge --> DepMapster
```

---

## 2. End-to-End Archetype I Pipeline (`flowchart LR`)

```mermaid
flowchart LR
    Stage1["1. Declaration and Attribute Trigger"]
    Stage2["2. Incremental Model Extraction"]
    Stage3["3. Resolution, Cycles and Strategy Binding"]
    Stage4["4. Code Emission and Analyzer Gate"]
    Stage5["5. Native AOT Runtime and Satellite Adaptation"]
    Stage6["6. Consumer Pattern Matching and DI Composition"]

    Stage1 --> Stage2
    Stage2 --> Stage3
    Stage3 --> Stage4
    Stage4 --> Stage5
    Stage5 --> Stage6
```

---

## 3. Compile-Time & Runtime Interaction Sequence (`sequenceDiagram`)

```mermaid
sequenceDiagram
    participant Dev as "Developer Code ([Mapper])"
    participant Analyzer as "MapperAnalyzer (ELM008, ELM009, ELM012)"
    participant Gen as "MapperGenerator (IIncrementalGenerator)"
    participant Emitter as "CodeEmitter & DependencyInjectionEmitter"
    participant App as "Runtime Consumer (.NET 10 / Native AOT)"

    Dev->>Analyzer: "Compile partial class / interface / record"
    Analyzer-->>Dev: "Report ELM008 (Reflection), ELM009 (dynamic), ELM012 (partial)"
    Dev->>Gen: "ForAttributeWithMetadataName(MapperAttribute)"
    Gen->>Gen: "Extract TypeMapping, validate AST (ELM026) and cycles (ELM010)"
    Gen->>Emitter: "Pass immutable EquatableArray models"
    Emitter-->>Dev: "Emit {Namespace}.{ClassName}.g.cs and Add{Assembly}Mappers()"
    App->>App: "Invoke generated Map(...) or Result.Map(...) with zero reflection"
```

---

## 4. Generator Lifecycle State Machine (`stateDiagram-v2`)

```mermaid
stateDiagram-v2
    [*] --> SyntaxScan : "Detect [Mapper] or [assembly: GenerateMapperRegistration]"
    SyntaxScan --> SemanticExtraction : "Build TypeMapping and DiagnosticsModel"
    SemanticExtraction --> IncrementalCacheHit : "EquatableArray<T> unchanged"
    IncrementalCacheHit --> [*] : "Reuse cached *.g.cs"
    SemanticExtraction --> ValidationFailed : "ELM001-ELM018 or ELM026-ELM028"
    ValidationFailed --> [*] : "Abort build with CodeFix provider"
    SemanticExtraction --> CodeSynthesis : "All members, factories, and strategies valid"
    CodeSynthesis --> EmittedBinary : "Emit *.g.cs, *Impl, and DI extensions"
    EmittedBinary --> RuntimeGuard : "Null source, checked() overflow, or Enum.IsDefined fail"
    EmittedBinary --> MappedResult : "Return new DTO or Result<TDest>"
    RuntimeGuard --> [*]
    MappedResult --> [*]
```

---

## 5. Core Contracts & Satellite Model (`classDiagram`)

```mermaid
classDiagram
    class IConverter~TSource, TDestination~ {
        <<interface>>
        +Convert(TSource source) TDestination
    }

    class MapperAttribute {
        +bool StrictMapping
    }

    class MapPropertyAttribute {
        +string SourceName
        +string DestinationName
    }

    class MapNullFallbackAttribute {
        +string DestinationName
        +string FallbackExpression
    }

    class MapValueAttribute {
        +string DestinationName
        +string ValueExpression
    }

    class EnumMappingStrategyAttribute {
        +EnumMappingStrategy Strategy
        +bool IgnoreCase
    }

    class GenerateMapperRegistrationAttribute {
        +string MethodName
        +string ClassName
        +MapperServiceLifetime Lifetime
        +bool IsPublic
    }

    class DomainPrimitiveToValueConverter~TPrimitive, TValue~ {
        +Convert(TPrimitive source) TValue
    }

    class StrongIdToValueConverter~TStrongId, TValue~ {
        +Convert(TStrongId source) TValue
    }

    class ValueToDomainPrimitiveConverter~TValue, TPrimitive~ {
        +Convert(TValue source) TPrimitive
    }

    class ValueToStrongIdConverter~TValue, TStrongId~ {
        +Convert(TValue source) TStrongId
    }

    class MapsterConverter~TSource, TDestination~ {
        +Convert(TSource source) TDestination
    }

    class ResultMappingExtensions {
        <<static>>
        +Map(Result~TSource~, Func) Result~TDest~
        +MapAsync(Task~Result~TSource~~, Func) Task~Result~TDest~~
        +MapAsync(ValueTask~Result~TSource~~, Func) ValueTask~Result~TDest~~
        +MapList(Result~IEnumerable~TSource~~, Func) Result~IReadOnlyList~TDest~~
        +MapListAsync(Task~Result~IEnumerable~TSource~~~, Func) Task~Result~IReadOnlyList~TDest~~~
    }

    IConverter~TSource, TDestination~ <|.. DomainPrimitiveToValueConverter~TPrimitive, TValue~
    IConverter~TSource, TDestination~ <|.. StrongIdToValueConverter~TStrongId, TValue~
    IConverter~TSource, TDestination~ <|.. ValueToDomainPrimitiveConverter~TValue, TPrimitive~
    IConverter~TSource, TDestination~ <|.. ValueToStrongIdConverter~TValue, TStrongId~
    IConverter~TSource, TDestination~ <|.. MapsterConverter~TSource, TDestination~
```

---

## 6. Member Resolution & Diagnostic Decision Tree (`flowchart TD`)

```mermaid
flowchart TD
    Start["Inspect destination member"] --> HasIgnore{"Has [MapIgnore]?"}
    HasIgnore -- "Yes" --> Skip["Skip destination member"]
    HasIgnore -- "No" --> HasValue{"Has [MapValue]?"}
    HasValue -- "Yes" --> CheckAst{"Valid AST (ELM026)?"}
    CheckAst -- "No" --> Err26["Emit ELM026 Error"]
    CheckAst -- "Yes" --> EmitVal["Emit literal or expression"]
    HasValue -- "No" --> HasProp{"Has [MapProperty]?"}
    HasProp -- "Yes" --> ResolvePath["Resolve source path (ELM027 if broken)"]
    HasProp -- "No" --> ResolveConv["Match source property case-insensitively (ELM005 if ambiguous)"]

    ResolvePath --> Found{"Source member found?"}
    ResolveConv --> Found

    Found -- "No" --> IsStrict{"StrictMapping == true?"}
    IsStrict -- "Yes" --> Err01["Emit ELM001 Error (CodeFix: MapIgnore / MapProperty)"]
    IsStrict -- "No" --> Skip

    Found -- "Yes" --> NullCheck{"Nullable source to non-nullable target?"}
    NullCheck -- "Yes" --> HasFallback{"Has [MapNullFallback]?"}
    HasFallback -- "No" --> Err04["Emit ELM004 Error (CodeFix: MapNullFallback)"]
    HasFallback -- "Yes" --> EmitFallback["Emit coalesce fallback expression"]
    NullCheck -- "No" --> Strategy["Select ConversionStrategy"]

    Strategy -- "Same / Widening" --> Direct["Emit direct assignment"]
    Strategy -- "Narrowing integer" --> Narrow["Emit checked() cast + ELM015 Warning"]
    Strategy -- "decimal to float/double" --> DecFloat["Emit cast + ELM025 Warning"]
    Strategy -- "DateTimeOffset to DateTime" --> TempLoss["Emit .UtcDateTime + ELM030 Warning"]
    Strategy -- "Enum to string" --> EnumStr["Emit zero-alloc nameof() switch"]
    Strategy -- "String to enum" --> StrEnum["Emit Enum.Parse + IsDefined + ELM016 Warning"]
    Strategy -- "Collection / Dictionary" --> CollLoop["Emit pre-sized imperative cloning loop"]
    Strategy -- "ValueObject / StrongId" --> VOWrap["Emit .Value unwrap or new/Create wrap"]
    Strategy -- "Nested / Derived" --> SubMap["Invoke companion partial method (ELM010 if cyclic)"]
    Strategy -- "Unsupported" --> Err03["Emit ELM003 Error (CodeFix: AddPartialMappingMethod)"]
```
