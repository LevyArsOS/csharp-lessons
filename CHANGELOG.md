# Changelog

All notable changes to this project are documented here. Format: [Keep a Changelog](https://keepachangelog.com), versioning: [SemVer](https://semver.org).

## [0.5.0](https://github.com/LevyArsOS/csharp-lessons/compare/v0.4.0...v0.5.0) - 2026-12-19

### Added
- **spatial-hash:** add CircleBody, UniformSpatialGrid, and benchmark [#26] (188d1ed)
- **parallel-loops:** add PhysicsBody, ParallelSimulation, and benchmark [#24] (45c4300)
- **zero-alloc-serialization:** add EntitySnapshot and SnapshotSerializer [#23] (ee632f3)
- **array-pool:** add NavigationGrid and GridPathfinder [#22] (8fc9e92)

### Fixed
- **tests:** disable TieredCompilation in test project [#74] (a6a6cf0)
- **tests:** warm up full frame count in DataLocalityTests [#71] (cc49a4f)

### Documentation
- **string-allocations:** note TMP_Text.SetCharArray for Unity Boehm GC [#70] (d9279e1)
- **spatial-hash:** add Portuguese tutorial [#26] (5703d19)
- **parallel-loops:** add Portuguese tutorial [#24] (93bf4af)
- **zero-alloc-serialization:** add Portuguese tutorial and update index [#23] (268aabe)
- **array-pool:** add Portuguese tutorial and update index [#22] (d32c643)

## [0.4.0](https://github.com/LevyArsOS/csharp-lessons/compare/v0.3.0...v0.4.0) - 2026-12-02

### Added
- **virtual-dispatch:** add EnemyData switch and IEnemyBehavior batches [#25] (421c900)
- **sparse-set:** add VelocityComponent, DictionaryStore, and SparseSet<T> [#21] (acb910c)
- **delegate-caching:** add entity state, listener, and dispatcher types [#20] (61f8d32)

### Fixed
- **tests:** warm up full frame count in HotPathAllocationsTests [#54] (2b9c6d1)

### Performance
- **sparse-set:** add BenchmarkDotNet suite [#21] (2789a59)
- **delegate-caching:** add BenchmarkDotNet suite [#20] (01269c1)

### Documentation
- **virtual-dispatch:** add Portuguese tutorial and update index [#25] (9a1f5b2)
- **sparse-set:** add Portuguese tutorial and update index [#21] (d3e4ccc)
- **tutorials:** upgrade HotPathAllocations and ObjectPooling diagrams [#57] (1e64d46)
- **delegate-caching:** add Portuguese tutorial and update index [#20] (47f7352)

## [0.3.0](https://github.com/LevyArsOS/csharp-lessons/compare/v0.2.0...v0.3.0) - 2026-11-15

### Added
- **string-allocations:** add CombatTextFormatter implementations [#19] (8be6abf)

### Documentation
- **readme:** organize topics into learning paths and update glossary [#43] (b726ed7)
- **readme:** document BenchmarkDotNet disassembly and memory CLI flags [#44] (61f3aa3)
- **string-allocations:** add benchmark results, bilingual tutorials, and glossary [#19] (126aede)

## [0.2.0](https://github.com/LevyArsOS/csharp-lessons/compare/v0.1.1...v0.2.0) - 2026-11-14

### Added
- **soa-vs-aos:** add AoS, SoA scalar, and SoA SIMD particle integrators [#18] (d53b1a1)
- **data-locality:** add ParticleClass, ParticleStruct and ParticleUpdateSimulator [#17] (7abad17)
- **hot-path-allocations:** add Entity, EntityWorld and HotPathQueries [#16] (c7e1a51)
- **object-pooling:** add Projectile, IObjectPool, ObjectPool and simulation [#15] (f87ce6f)
- **struct-vs-class:** add benchmark and performance analysis [#14] (fc08699)

### Documentation
- **soa-vs-aos:** add benchmark report, bilingual tutorials, and glossary [#18] (ed7b6ef)
- **data-locality:** add benchmark results, tutorials, README and glossary entries [#17] (3d01848)
- **hot-path-allocations:** add benchmark results, tutorials, README and glossary entries [#16] (024f204)
- **object-pooling:** add benchmark results, tutorials, README and glossary entries [#15] (03e44ed)
- **struct-vs-class:** update topics table and glossary [#14] (deaa394)

## [0.1.1](https://github.com/LevyArsOS/csharp-lessons/compare/v0.1.0...v0.1.1) - 2026-11-05

### Documentation
- expand the contributing guide with setup, conventions and lesson steps (117ff7d)
- restructure the README with badges, contents and lesson layout (476b332)

### Maintenance
- drop the spec check and spec links from CI and contributor docs (4e767db)
- remove task 4 specification from the repository (74c863b)
- remove task 2 specification from the repository (7cf16d2)

## [0.1.0] - 2026-11-05

### Fixed
- match nullable signatures of IComparable.CompareTo in the Boxing examples (f0f92ea)

### Documentation
- document the check script and contribution flow (6f1c55e)

### Maintenance
- pin a full SDK version in global.json for setup-dotnet (6faf92e)
- stop tracking IDE project files (d117512)
- add scripts/check and xunit tests for the Boxing data types (2625fad)
- add project standard files (CI, dependabot, contributing, glossary) (d945823)
- drop per-user IDE settings and translate config comments (e922820)
