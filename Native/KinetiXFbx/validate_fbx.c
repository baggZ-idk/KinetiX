#include "ufbx.h"

#include <stdio.h>

int main(int argc, char **argv)
{
    if (argc != 2) {
        fprintf(stderr, "Usage: %s file.fbx\n", argv[0]);
        return 1;
    }

    ufbx_error error;
    ufbx_scene *scene = ufbx_load_file(argv[1], NULL, &error);

    if (!scene) {
        fprintf(stderr, "FBX load failed: %s\n", error.description);
        return 2;
    }

    printf("Nodes: %zu\n", scene->nodes.count);
    printf("Animation stacks: %zu\n", scene->anim_stacks.count);

    size_t bone_count = 0;

    for (size_t i = 0; i < scene->nodes.count; i++) {
        ufbx_node *node = scene->nodes.data[i];

        if (!node->bone) {
            continue;
        }

        bone_count++;

        printf(
            "Bone: %-24s Parent: %s\n",
            node->name.data,
            node->parent ? node->parent->name.data : "(none)"
        );
    }

    printf("Total bones: %zu\n", bone_count);

    ufbx_node *hand = ufbx_find_node(scene, "body_left_hand");

    if (hand && scene->anim) {
        const double times[] = { 0.0, 0.5, 1.0, 1.5, 2.0 };

        for (size_t i = 0; i < 5; i++) {
            ufbx_transform transform =
                ufbx_evaluate_transform(scene->anim, hand, times[i]);

            printf(
                "Hand at %.1fs: (%.4f, %.4f, %.4f)\n",
                times[i],
                transform.translation.x,
                transform.translation.y,
                transform.translation.z
            );
        }
    } else {
        printf("Hand animation could not be evaluated.\n");
    }

    ufbx_free_scene(scene);
    return 0;
}
