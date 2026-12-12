struct VertexInput
{
    float3 position : POSITION;
    float3 color : COLOR;
};

struct VertexOutput
{
    float4 position : SV_Position;
    float3 color : COLOR;
};

cbuffer Uniforms
{
    float3 v;
};

[shader("vertex")]
VertexOutput vertexMain(VertexInput input)
{
    VertexOutput output;
    
    output.position = float4(input.position + v, 1);
    
    output.color = input.color;
    
    return output;
}

[shader("fragment")]
float4 fragmentMain(VertexOutput input): SV_Target
{
    return float4(input.color, 1.0);
}