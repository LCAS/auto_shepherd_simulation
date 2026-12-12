# Group 5 – ShepSim
![ezgif-44c6071baa7697](https://github.com/user-attachments/assets/52a8d676-e903-4354-8d7b-3ba9e8433f60)


## Goal:
Provided is a simulation environment using the Unity3D game engine. The environment contains controllable models for sheep and dogs. The overall goal for this group is to develop the environment to simulate the organic flocking of sheep, assess the impact of the robot dogs, and to explore the control of this influence towards achieving the target location.

## Preparation in Advance:
- Ensure you have available 15GB for Unity 3D and the [ShepSim](https://github.com/LCAS/auto_shepherd_simulation) simulation files
- Install [Unity Hub](https://unity.com/download) and through it, Unity Editor 6000.0.76f1
- Following the [Getting-Started](https://github.com/LCAS/auto_shepherd_simulation/wiki/Getting-Started) instructions, ensure the simulation ready to run
- Some materials on Boids: [Coding Adventure](https://www.youtube.com/watch?v=bqtqltqcQhw), [Dan.onl](https://boids.dan.onl/)
- Some materials on Unity: [Game Makers Toolkit](https://www.youtube.com/watch?v=XtQMytORBmM)
- Some materials on ROS#: [Siemens/ROS-Sharp](https://github.com/siemens/ros-sharp)

## Activities:

### Primary Activity:
`Prediction and Control Server` – develop a control strategy for influencing the movement of the sheep around the field by the dog.

### Secondary Activity:
`Boid Training Server` – develop a closed-loop natural systems training server, using inputs from the Computer Vision group to refine the sheep Boid parameters.

### Stretch Activity:
`Simulation Server` – work with the Drone and the Computer Vision groups to develop the simulation for piping synthetic data generation of drone images.

## Outcomes:
Through these activities, the group will gain experience in natural system simulation and multi-robot cooperation. These activities will culminate in an open-access cross-platform system for experimentation. By the end of the week, group members will have prepared enough in this work to begin considerations of quantifiable experimentations and exploration into potential publication opportunities.

## Future Engagement:
The resulting simulation will be used as a framework for many experiments going forward. Group members will have opportunities to engage with such works and subsequent publications.
___

## Image capture

In the Field Simulation scene, press Space during play to capture each camera listed on the **Data Collection** object's Image Capture Collector. The list references the existing scene cameras; it does not change their parents. Add or remove cameras in the Inspector as needed.

Each camera produces three PNGs in the `Captures` folder under Unity's `Application.persistentDataPath`: a debug image, a raw image without the configured debug layers, and a ground-truth image. A capture shares a timestamp across cameras, with filenames in the form `<timestamp>_<camera GameObject name>_<debug|raw|gt>.png`. The Console logs the full output paths and any capture errors. Camera names must be distinct after invalid filename characters are replaced.

The collector also exposes the capture key, layer masks, and ground-truth materials in the Inspector. Capture dimensions follow each camera's pixel dimensions.

## Building the ros container
To start and build up the docker container clone the repo
```
cd docker
./docker_start.sh
```

If you make changes to nodes just run `bash` in your terminal or run the following
```
source ~/.bashrc
```


X11 forwarding
```
sudo apt-get install libxcb-randr0-dev libxcb-xtest0-dev libxcb-xinerama0-dev libxcb-shape0-dev libxcb-xkb-dev
export QT_DEBUG_PLUGINS=1
```
