plugins {
    kotlin("jvm")
}

dependencies {
    testImplementation(project(":aumo-backend"))
    testImplementation(kotlin("test"))
    testImplementation("io.ktor:ktor-server-test-host-jvm:3.0.3")
}

tasks.test {
    useJUnitPlatform()
}
