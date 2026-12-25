```

aumo-backend-ktor/
├── settings.gradle.kts
├── build.gradle.kts
├── gradle.properties
├── au-domain/
│   ├── build.gradle.kts
│   └── src/main/kotlin/com/aumo/domain/
│       └── model/
│           └── UserId.kt
├── au-application/
│   ├── build.gradle.kts
│   └── src/main/kotlin/com/aumo/application/
│       ├── ports/
│       │   └── TokenVerifier.kt
│       └── usecase/
│           └── GetCurrentUserUseCase.kt
├── au-infrastructure/
│   ├── build.gradle.kts
│   └── src/main/kotlin/com/aumo/infrastructure/
│       ├── auth/
│       │   └── GoogleTokenVerifier.kt
│       └── di/
│           └── InfrastructureModule.kt
├── aumo-backend/
│   ├── build.gradle.kts
│   └── src/main/kotlin/com/aumo/api/
│       ├── Application.kt
│       ├── plugins/
│       │   ├── Routing.kt
│       │   ├── Serialization.kt
│       │   └── Security.kt
│       └── routes/
│           └── HealthRoutes.kt
└── aumo-backend-test/
    ├── build.gradle.kts
    └── src/test/kotlin/com/aumo/api/
        └── HealthRoutesTest.kt
