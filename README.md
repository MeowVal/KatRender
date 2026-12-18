# KatRender 
KatRender is a Vulkan renderer written in C#, built using the Brutal Framework and Slang for shader development.

The goal is to develop a real-time rasterisation renderer capable of handling both 2D and 3D graphics, with the longer-term aim of integrating it into a custom game engine.

The project is currently a work in progress, with a focus on building and understanding the underlying rendering systems.

##  Current Features

- Vulkan-based rendering using dynamic rendering
- Shader compilation using Slang
- GPU buffer and texture management
- Vulkan memory allocation using VMA
- Custom Dear ImGui renderer with texture management
- Basic interactive rendering demos

## Demos
The triangle demo is a simple triangle with different colours in each corner:
<img width="857" height="669" alt="image" src="https://github.com/user-attachments/assets/65f2f487-70e1-4a62-b1bd-0d346ed81967" />
The Rotating Square Demo is a simple animation demo of a square rotating: 

https://github.com/user-attachments/assets/54c312fa-7cb9-4e13-8301-6dce73983eef

The Bouncing Ball Demo is a simple animation of a ball bouncing up and down:



https://github.com/user-attachments/assets/28008f86-7159-4f4d-b83e-07da7be73009



The current drawing demo allows users to:

- Place coloured squares using mouse input
- Change the drawing colour
- Change the background colour
- Clear the canvas
<img width="764" height="788" alt="image" src="https://github.com/user-attachments/assets/f80b267f-d92d-437a-b83d-ba62f4433371" />

## Future Plans

- Expand support for 2D and 3D rendering
- Develop more reusable rendering abstractions
- Integrate the renderer into a broader game engine

## Status
KatRender is an experimental project under active development. Features, APIs, and architecture are subject to change.
