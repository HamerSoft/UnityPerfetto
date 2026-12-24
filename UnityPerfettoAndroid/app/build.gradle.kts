plugins {
    alias(libs.plugins.android.application)
    alias(libs.plugins.kotlin.compose)
}

val unityLibraryDirProp = providers.gradleProperty("unityLibraryDir").orNull?.let { rootProject.file(it) }
val unityLibraryDir = when {
    unityLibraryDirProp != null && unityLibraryDirProp.isDirectory -> unityLibraryDirProp
    rootProject.file("unityLibraryExport/unityLibrary").isDirectory -> rootProject.file("unityLibraryExport/unityLibrary")
    rootProject.file("unityLibraryExport").isDirectory -> rootProject.file("unityLibraryExport")
    else -> rootProject.file("unityLibraryExport/unityLibrary")
}
val hasUnityLibrary = unityLibraryDir.isDirectory

android {
    namespace = "com.hamersoft.unityperfetto"
    compileSdk {
        version = release(37)
    }

    defaultConfig {
        applicationId = "com.hamersoft.unityperfetto"
        // Unity export (6000.4.x) requires minSdk 25; bump when UaaL is integrated.
        minSdk = if (hasUnityLibrary) 25 else 24
        targetSdk = 36
        versionCode = 1
        versionName = "1.0"

        testInstrumentationRunner = "androidx.test.runner.AndroidJUnitRunner"
    }

    buildTypes {
        release {
            isMinifyEnabled = false
            proguardFiles(
                getDefaultProguardFile("proguard-android-optimize.txt"),
                "proguard-rules.pro"
            )
        }
    }
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_11
        targetCompatibility = JavaVersion.VERSION_11
    }
    buildFeatures {
        compose = true
    }
    packagingOptions {
        // :unityLibrary (Unity plugin) and :perfetto-bindings build the same native core
        // from native/; keep one copy in the host APK.
        pickFirst("lib/**/libunityperfetto.so")
    }
}

dependencies {
    implementation(project(":perfetto-bindings"))
    if (hasUnityLibrary) {
        implementation(project(":unityLibrary"))
    }
    implementation(libs.androidx.core.ktx)
    implementation(libs.androidx.lifecycle.runtime.ktx)
    implementation(libs.androidx.activity.compose)
    implementation(platform(libs.androidx.compose.bom))
    implementation(libs.androidx.compose.ui)
    implementation(libs.androidx.compose.ui.graphics)
    implementation(libs.androidx.compose.ui.tooling.preview)
    implementation(libs.androidx.compose.material3)
    testImplementation(libs.junit)
    androidTestImplementation(libs.androidx.junit)
    androidTestImplementation(libs.androidx.espresso.core)
    androidTestImplementation(platform(libs.androidx.compose.bom))
    androidTestImplementation(libs.androidx.compose.ui.test.junit4)
    debugImplementation(libs.androidx.compose.ui.tooling)
    debugImplementation(libs.androidx.compose.ui.test.manifest)
}