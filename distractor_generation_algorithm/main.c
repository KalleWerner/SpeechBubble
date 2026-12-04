#include <stdint.h>
#include <stdio.h>
#include "raylib.h"
#include "rcamera.h"

// https://github.com/BareRose/ranxoshi256
#define RANXOSHI256_IMPLEMENTATION
#include "ranxoshi256.h"

typedef struct{
    uint8_t shapeType;
    uint32_t color;
    Vector3 position;
} distractor;

// get a random integer between rangeMin and rangeMax
uint8_t numba(struct ranxoshi256* prng, uint8_t rangeMin, uint8_t rangeMax){
    if(rangeMax <= rangeMin) return 0;
    return rangeMin + ranxoshi256Next(prng)%(rangeMax - rangeMin + 1);
}

void generateDistractors(distractor* distractors, const uint32_t MAX_distractor, const float width, const float height, const float depth, struct ranxoshi256* prng){
    for(uint32_t index = 0; index<MAX_distractor; index++){
        distractors[index] = (distractor){
            .shapeType = numba(prng, 0, 3),
            .color = numba(prng, 0, 3),
            .position = {
                ranxoshi256FloatCO(prng) * width,
                ranxoshi256FloatCO(prng) * height,
                ranxoshi256FloatCO(prng) * depth,
            },
        };
    }
}

/*
Generate distractors  => verify ring model or fitt’s law
Generators of distractors : 10 examples for sparse and crowded
Colors : 4 primary colors (blue,red,green,yellow)
Shapes: pyramid (triangle), sphere (circle), cube (square), donut (torus)
Bg color : grey or white
*/

int main(void){
    SetTraceLogLevel(LOG_WARNING);
    SetConfigFlags(FLAG_WINDOW_RESIZABLE);
    SetTargetFPS(30);
    InitWindow(800, 600, "Distractors generation");

    const uint32_t MAX_distractor = 100;
    distractor distractors[MAX_distractor];

    const Color COLORS[4] = { RED, BLUE, YELLOW, GREEN };

    const uint8_t CIRCLE = 0;
    const uint8_t SQUARE = 1;
    const uint8_t TRIANGLE = 2;
    const uint8_t TORUS = 3;

    const float width = 32;
    const float height = 32;
    const float depth = 32;

    // prng
    struct ranxoshi256 prng;
    ranxoshi256Seed(&prng, (const unsigned char*)"flag is win, baba is you");

    generateDistractors(distractors, MAX_distractor, width, height, depth, &prng);

    printf("distractors : %d\nshape | color |     x |     y |     z |\n", MAX_distractor);
    for(uint32_t index = 0; index<MAX_distractor; index++){
        printf("%5d | %5d | ", distractors[index].shapeType, distractors[index].color);
        printf("%5.2f | %5.2f | %5.2f |\n", distractors[index].position.x, distractors[index].position.y, distractors[index].position.z);
    }

    Camera3D camera = {
        .position = {35,20,40},
        .target = {0,0,0},
        .up = {0,1,0},
        .fovy = 60,
        .projection = CAMERA_PERSPECTIVE,
    };

    Mesh torusMesh = GenMeshTorus(0.3, 1, 6, 6);
    Mesh tetraMesh = GenMeshCone(0.5, 0.6, 3);
    Model torusModel = LoadModelFromMesh(torusMesh);
    Model tetraModel = LoadModelFromMesh(tetraMesh);

    while(!WindowShouldClose()){
        Vector2 mouseDelta = GetMouseDelta();
        CameraYaw(&camera, mouseDelta.x*-0.01, true);
        CameraPitch(&camera, mouseDelta.y*-0.01, false, true, false);
        CameraMoveToTarget(&camera, GetMouseWheelMove());

        if(IsKeyReleased(KEY_G)){
            generateDistractors(distractors, MAX_distractor, width, height, depth, &prng);
        }

        BeginDrawing();
        ClearBackground(DARKGRAY);

        BeginMode3D(camera);
        DrawCubeWires((Vector3){0,0,0}, width, height, depth, WHITE);

        for(uint32_t index=0; index<MAX_distractor; index++){
            Vector3 pos = {
                distractors[index].position.x - width/2,
                distractors[index].position.y - height/2,
                distractors[index].position.z - depth/2,
            };
            Color color = COLORS[distractors[index].color];

            switch(distractors[index].shapeType){
                case CIRCLE:
                    DrawSphere(pos, 0.5, color);
                    break;
                case SQUARE:
                    DrawCube(pos, 1, 1, 1, color);
                    break;
                case TRIANGLE:
                    DrawModel(tetraModel, pos, 1, color);
                    break;
                case TORUS:
                    DrawModel(torusModel, pos, 1, color);
                    break;
            }
        }
        EndMode3D();

        DrawText("distractors", 20, 20, 20, WHITE);
        EndDrawing();
    }

    UnloadModel(torusModel);
    UnloadModel(tetraModel);
    CloseWindow();
    return 0;
}
