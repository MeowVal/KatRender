struct PushConstants
{
    float2 scale;
    float2 translate;
}

[[vk_push_constant]]
ConstantBuffer<PushConstants> gPc;

struct VertexInput
{
    [[vk_location(0)]] float2 position;
    [[vk_location(1)]] float2 uv;
    [[vk_location(2)]] float4 color;
};

struct VertexOutput
{
    float4 position : SV_Position;
    
    [[vk_location(0)]]
    float4 color;
    
    [[vk_location(1)]]
    float2 uv;
};

cbuffer Uniforms
{
    float theta;
};

[shader("vertex")]
VertexOutput vertexMain(VertexInput input)
{
    VertexOutput output;
    
    output.color = input.color;
    output.uv = input.uv;

    
    
    output.position = float4(input.position * gPc.scale + gPc.translate, 0.0, 1.0);
    return output;
}
[[vk_binding(0, 0)]]
Sampler2D gTexture;

[shader("fragment")]
float4 fragmentMain(VertexOutput input): SV_Target
{
    return input.color * gTexture.Sample(input.uv); 
}