pluginManagement {
    repositories {
        gradlePluginPortal()
        mavenCentral()
        google()
    }
}

dependencyResolutionManagement {
    repositoriesMode.set(RepositoriesMode.FAIL_ON_PROJECT_REPOS)
    repositories {
        mavenCentral()
    }
}

rootProject.name = "aumo-backend-ktor"

include(
    "au-domain",
    "au-application",
    "au-infrastructure",
    "aumo-backend",
    "aumo-backend-test"
)
