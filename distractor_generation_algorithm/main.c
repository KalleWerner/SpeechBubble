#include <stdint.h>
#include <stdio.h>

// https://github.com/BareRose/ranxoshi256
#define RANXOSHI256_IMPLEMENTATION
#include "ranxoshi256.h"

typedef struct{
    float x;
    float y;
    float z;
} vector;

typedef struct{
    uint8_t shapeType;
    uint32_t color;
    vector position;
} distractor;

// get a random integer between rangeMin and rangeMax
uint8_t numba(const struct ranxoshi256* prng, uint8_t rangeMin, uint8_t rangeMax){
    if(rangeMax <= rangeMin) return 0;
    return rangeMin + ranxoshi256Next(prng)%(rangeMax - rangeMin + 1);
}

/*
Generate distractors  => verify ring model or fitt’s law
Generators of distractors : 10 examples for sparse and crowded
Colors : 4 primary colors (blue,red,green,yellow)
Shapes: pyramid (triangle), sphere (circle), cube (square), donut (torus)
Bg color : grey or white
*/

int main(void){
    const uint32_t MAX_distractor = 10;
    distractor array[MAX_distractor];

    // const uint32_t RED = 0xFF0000;
    // const uint32_t BLUE = 0x0000FF;
    // const uint32_t YELLOW = 0xFFEA00;
    // const uint32_t GREEN = 0x00FF00;
    // const uint32_t COLORS[4] = { RED, BLUE, YELLOW, GREEN };

    // const uint8_t CIRCLE = 0;
    // const uint8_t SQUARE = 1;
    // const uint8_t TRIANGLE = 2;
    // const uint8_t TORUS = 3;

    const float width = 32;
    const float height = 32;
    const float depth = 32;

    // prng
    struct ranxoshi256 prng;
    ranxoshi256Seed(&prng, (const unsigned char*)"flag is win, baba is you");

    for(uint32_t index = 0; index<MAX_distractor; index++){
        array[index] = (distractor){
            .shapeType = numba(&prng, 0, 3),
            .color = numba(&prng, 0, 3),
            .position = {
                ranxoshi256FloatCO(&prng) * width,
                ranxoshi256FloatCO(&prng) * height,
                ranxoshi256FloatCO(&prng) * depth,
            },
        };
    }

    printf("distractors : %d\nshape | color |     x |     y |     z |\n", MAX_distractor);
    for(uint32_t index = 0; index<MAX_distractor; index++){
        printf("%5d | %5d | ", array[index].shapeType, array[index].color);
        printf("%5.2f | %5.2f | %5.2f |\n", array[index].position.x, array[index].position.y, array[index].position.z);
    }

    return 0;
}
