#include "ufbx_write.h"

#include <stdbool.h>
#include <stdint.h>
#include <stdio.h>
#include <math.h>
#include <stdlib.h>
#include <string.h>

#if defined(_WIN32)
    #define XRM_EXPORT __declspec(dllexport)
#else
    #define XRM_EXPORT __attribute__((visibility("default")))
#endif

#define XRM_TRANSFORM_SIZE 7

static bool finite_transform(const double *t)
{
    for (int i = 0; i < XRM_TRANSFORM_SIZE; i++) {
        if (!isfinite(t[i])) return false;
    }
    return true;
}

static ufbxw_quat normalize_quaternion(const double *t)
{
    double x = t[3];
    double y = t[4];
    double z = t[5];
    double w = t[6];

    double length = sqrt(x*x + y*y + z*z + w*w);

    if (length < 1e-12) {
        return (ufbxw_quat){ 0.0, 0.0, 0.0, 1.0 };
    }

    return (ufbxw_quat) {
        x / length,
        y / length,
        z / length,
        w / length
    };
}





static ufbxw_vec3 quaternion_to_euler_xyz(ufbxw_quat q)
{
    const double rad_to_deg = 180.0 / 3.14159265358979323846;

    double sin_x = 2.0 * (q.w*q.x + q.y*q.z);
    double cos_x = 1.0 - 2.0 * (q.x*q.x + q.y*q.y);

    double sin_y = 2.0 * (q.w*q.y - q.z*q.x);
    double sin_z = 2.0 * (q.w*q.z + q.x*q.y);
    double cos_z = 1.0 - 2.0 * (q.y*q.y + q.z*q.z);

    if (sin_y > 1.0) sin_y = 1.0;
    if (sin_y < -1.0) sin_y = -1.0;

    return (ufbxw_vec3) {
        atan2(sin_x, cos_x) * rad_to_deg,
        asin(sin_y) * rad_to_deg,
        atan2(sin_z, cos_z) * rad_to_deg
    };
}


static int64_t timestamp_to_frame(
    int64_t timestamp_us,
    int64_t first_timestamp_us,
    double sample_rate
) {
    double elapsed_seconds =
        (double)(timestamp_us - first_timestamp_us) / 1000000.0;

    return (int64_t)llround(elapsed_seconds * sample_rate);
}

static ufbxw_ktime frame_to_ktime(
    int64_t frame,
    double sample_rate
) {
    return (ufbxw_ktime)llround(
        (double)frame * (double)UFBXW_KTIME_SECOND / sample_rate
    );
}

static double unwrap_angle(double angle, double previous)
{
    while (angle - previous > 180.0) angle -= 360.0;
    while (angle - previous < -180.0) angle += 360.0;
    return angle;
}

static bool valid_arguments(
    const char *output_path,
    int32_t bone_count,
    const char *const *names,
    const int32_t *parents,
    const double *rest_transforms,
    int32_t frame_count,
    double sample_rate,
    const int64_t *timestamps_us,
    const double *frame_transforms,
    const uint8_t *validity
) {
    if (!output_path || !output_path[0]) return false;
    if (bone_count <= 0 || !names || !parents || !rest_transforms) return false;

    if (frame_count < 0) return false;
    if (!isfinite(sample_rate) || sample_rate <= 0.0) return false;

    if (frame_count > 0 &&
        (!timestamps_us || !frame_transforms || !validity)) {
        return false;
    }

    for (int32_t i = 0; i < bone_count; i++) {
        if (!names[i] || !names[i][0]) return false;
        if (parents[i] < -1 || parents[i] >= bone_count || parents[i] == i) {
            return false;
        }

        if (!finite_transform(&rest_transforms[i * XRM_TRANSFORM_SIZE])) {
            return false;
        }
    }

    for (int32_t i = 0; i < frame_count; i++) {
        if (i > 0 && timestamps_us[i] <= timestamps_us[i - 1]) {
            return false;
        }
    }

    return true;
}

XRM_EXPORT int kinetix_export(
    const char *output_path,
    int32_t bone_count,
    const char *const *names,
    const int32_t *parents,
    const double *rest_transforms,
    int32_t frame_count,
    double sample_rate,
    const int64_t *timestamps_us,
    const double *frame_transforms,
    const uint8_t *validity
) {
    if (!valid_arguments(
        output_path,
        bone_count,
        names,
        parents,
        rest_transforms,
        frame_count,
        sample_rate,
        timestamps_us,
        frame_transforms,
        validity
    )) {
        return 1;
    }

    ufbxw_scene_opts scene_opts = { 0 };
    ufbxw_scene *scene = ufbxw_create_scene(&scene_opts);

    if (!scene) return 2;

    ufbxw_node *nodes = calloc((size_t)bone_count, sizeof(ufbxw_node));

    if (!nodes) {
        ufbxw_free_scene(scene);
        return 3;
    }

    int result = 0;



    for (int32_t i = 0; i < bone_count; i++) {
        const double *rest = &rest_transforms[i * XRM_TRANSFORM_SIZE];

        ufbxw_node node = ufbxw_create_node(scene);

        if (node.id == 0) {
            result = 4;
            goto cleanup;
        }

        nodes[i] = node;

        ufbxw_set_name(scene, node.id, names[i]);

        ufbxw_node_set_rotation_order(
            scene,
            node,
            UFBXW_ROTATION_ORDER_XYZ
        );

        ufbxw_node_set_translation(
            scene,
            node,
            (ufbxw_vec3){ rest[0], rest[1], rest[2] }
        );

        ufbxw_node_set_rotation_quat(
            scene,
            node,
            normalize_quaternion(rest),
            UFBXW_ROTATION_ORDER_XYZ
        );

        ufbxw_create_bone(
            scene,
            parents[i] < 0 ? UFBXW_BONE_ROOT : UFBXW_BONE_LIMB_NODE,
            node
        );
    }



    for (int32_t i = 0; i < bone_count; i++) {
        if (parents[i] >= 0) {
            ufbxw_node_set_parent(
                scene,
                nodes[i],
                nodes[parents[i]]
            );
        }
    }

    if (frame_count > 0) {
        ufbxw_anim_layer layer = ufbxw_get_default_anim_layer(scene);
        ufbxw_anim_stack stack = ufbxw_get_default_anim_stack(scene);

        int64_t first_timestamp = timestamps_us[0];

        int64_t last_frame = timestamp_to_frame(
            timestamps_us[frame_count - 1],
            first_timestamp,
            sample_rate
        );

        ufbxw_ktime start_time = 0;
        ufbxw_ktime end_time = frame_to_ktime(last_frame, sample_rate);

        ufbxw_anim_stack_set_time_range(
            scene,
            stack,
            start_time,
            end_time
        );







        for (int32_t bone = 0; bone < bone_count; bone++) {
            ufbxw_anim_prop translation =
                ufbxw_node_animate_translation(scene, nodes[bone], layer);

            ufbxw_anim_prop rotation =
                ufbxw_node_animate_rotation(scene, nodes[bone], layer);

            const double *rest =
                &rest_transforms[bone * XRM_TRANSFORM_SIZE];

            ufbxw_vec3 rest_position = {
                rest[0], rest[1], rest[2]
            };

            ufbxw_vec3 rest_rotation =
                quaternion_to_euler_xyz(normalize_quaternion(rest));

            for (size_t axis = 0; axis < 3; axis++) {
                const double position_values[] = {
                    rest_position.x, rest_position.y, rest_position.z
                };

                const double rotation_values[] = {
                    rest_rotation.x, rest_rotation.y, rest_rotation.z
                };

                ufbxw_anim_set_default_value(
                    scene,
                    translation,
                    axis,
                    position_values[axis]
                );

                ufbxw_anim_set_default_value(
                    scene,
                    rotation,
                    axis,
                    rotation_values[axis]
                );
            }

            bool have_previous_rotation = false;
            ufbxw_vec3 previous_rotation = rest_rotation;

            for (int32_t frame = 0; frame < frame_count; frame++) {
                size_t sample_index =
                    (size_t)frame * (size_t)bone_count + (size_t)bone;

                if (!validity[sample_index]) continue;

                const double *sample =
                    &frame_transforms[sample_index * XRM_TRANSFORM_SIZE];

                if (!finite_transform(sample)) continue;

                int64_t frame_index = timestamp_to_frame(
                    timestamps_us[frame],
                    first_timestamp,
                    sample_rate
                );

                ufbxw_ktime time = frame_to_ktime(frame_index, sample_rate);





                bool superseded = false;

                for (int32_t next = frame + 1; next < frame_count; next++) {
                    int64_t next_frame_index = timestamp_to_frame(
                        timestamps_us[next],
                        first_timestamp,
                        sample_rate
                    );

                    if (next_frame_index != frame_index)
                        break;

                    size_t next_sample_index =
                        (size_t)next * (size_t)bone_count + (size_t)bone;

                    if (!validity[next_sample_index])
                        continue;

                    const double *next_sample =
                        &frame_transforms[next_sample_index * XRM_TRANSFORM_SIZE];

                    if (finite_transform(next_sample)) {
                        superseded = true;
                        break;
                    }
                }

                if (superseded)
                    continue;

                ufbxw_vec3 position = {
                    sample[0], sample[1], sample[2]
                };

                ufbxw_vec3 euler =
                    quaternion_to_euler_xyz(normalize_quaternion(sample));

                if (have_previous_rotation) {
                    euler.x = unwrap_angle(euler.x, previous_rotation.x);
                    euler.y = unwrap_angle(euler.y, previous_rotation.y);
                    euler.z = unwrap_angle(euler.z, previous_rotation.z);
                }

                ufbxw_anim_add_keyframe_vec3(
                    scene,
                    translation,
                    time,
                    position,
                    UFBXW_KEYFRAME_LINEAR
                );

                ufbxw_anim_add_keyframe_vec3(
                    scene,
                    rotation,
                    time,
                    euler,
                    UFBXW_KEYFRAME_LINEAR
                );

                previous_rotation = euler;
                have_previous_rotation = true;
            }

            ufbxw_anim_finish_keyframes(scene, translation);
            ufbxw_anim_finish_keyframes(scene, rotation);
        }
    }

    ufbxw_prepare_scene(scene, &ufbxw_default_prepare_opts);

    ufbxw_save_opts save_opts = { 0 };
    save_opts.format = UFBXW_SAVE_FORMAT_BINARY;
    save_opts.version = 7500;

    ufbxw_error error = { 0 };

    if (!ufbxw_save_file(scene, output_path, &save_opts, &error)) {
        fprintf(
            stderr,
            "KinetiX FBX export failed: %.*s\n",
            (int)error.description_length,
            error.description
        );

        result = 5;
    }

cleanup:
    free(nodes);
    ufbxw_free_scene(scene);

    return result;
}

