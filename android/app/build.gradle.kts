plugins {
    alias(libs.plugins.android.application)
    alias(libs.plugins.kotlin.compose)
    alias(libs.plugins.kotlin.serialization)
    alias(libs.plugins.roborazzi)
}

// La versión se cambia aquí y en windows/ (IceGloo.csproj e instalador.iss): las dos apps llevan la misma. El código para Android sale solo: 3.0.0 → 30000.
val version = "3.0.0"
val etapa = "beta 10"
val (mayor, menor, parche) = version.split(".").map(String::toInt)

android {
    namespace = "com.icegloo.app"
    compileSdk { version = release(37) { minorApiLevel = 2 } }
    defaultConfig {
        applicationId = "com.icegloo.app"
        minSdk = 26
        targetSdk = 36
        versionCode = mayor * 10000 + menor * 100 + parche
        versionName = version
        testInstrumentationRunner = "androidx.test.runner.AndroidJUnitRunner"
        // Solo la clave "publishable", que es pública. Nunca una service_role.
        buildConfigField("String", "SUPABASE_URL", "\"https://uwqmmnlxapcxejtnnhzs.supabase.co\"")
        buildConfigField("String", "SUPABASE_KEY", "\"sb_publishable_4kSjmVRyLvesfJo_gkLVtQ_Dy0dbG72\"")
        buildConfigField("String", "WEB", "\"https://luisjadiel446-pk.github.io/icegGoo/\"")
    }
    buildFeatures { compose = true; buildConfig = true }
    val clave = System.getenv("ANDROID_KEYSTORE_PATH")
    signingConfigs {
        if (clave != null) create("estable") {
            storeFile = file(clave)
            storePassword = System.getenv("ANDROID_KEYSTORE_PASSWORD")
            keyAlias = System.getenv("ANDROID_KEY_ALIAS")
            keyPassword = System.getenv("ANDROID_KEY_PASSWORD")
        }
    }
    buildTypes {
        release {
            isMinifyEnabled = true
            isShrinkResources = true
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"), "proguard-rules.pro")
            if (clave != null) signingConfig = signingConfigs.getByName("estable")
        }
        // Igual de rápida que la final, pero se instala junto a la 2.0.0.
        create("beta") {
            initWith(getByName("release"))
            applicationIdSuffix = ".beta"
            versionNameSuffix = " $etapa"
            signingConfig = signingConfigs.getByName(if (clave != null) "estable" else "debug")
            matchingFallbacks += "release"
        }
    }
    compileOptions { sourceCompatibility = JavaVersion.VERSION_17; targetCompatibility = JavaVersion.VERSION_17 }
    testOptions.unitTests { isIncludeAndroidResources = true; all { it.maxParallelForks = 2 } }
    packaging.resources.excludes += "/META-INF/{AL2.0,LGPL2.1,versions/**}"
}

dependencies {
    implementation(platform(libs.compose.bom))
    implementation(libs.compose.ui)
    implementation(libs.compose.material3)
    implementation(libs.activity.compose)
    implementation(libs.lifecycle.viewmodel)
    implementation(libs.lifecycle.runtime)
    implementation(platform(libs.supabase.bom))
    implementation(libs.supabase.auth)
    implementation(libs.supabase.postgrest)
    implementation(libs.supabase.storage)
    implementation(libs.ktor.okhttp)
    implementation(libs.coil.compose)
    implementation(libs.coil.network)
    implementation(libs.qrcode)
    debugImplementation(libs.compose.test.manifest)
    testImplementation(libs.junit)
    testImplementation(libs.coroutines.test)
    testImplementation(platform(libs.compose.bom))
    testImplementation(libs.compose.test)
    testImplementation(libs.robolectric)
    testImplementation(libs.roborazzi)
    testImplementation(libs.roborazzi.compose)
    androidTestImplementation(libs.test.runner)
    androidTestImplementation(libs.junit)
}
