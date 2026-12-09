struct VertexInput
{
    float2 position : POSITION;
    float3 color : COLOR;
};

struct VertexOutput
{
    float4 position : SV_Position;
    float3 color : COLOR;
};

cbuffer Uniforms
{
    float theta;
};

[shader("vertex")]
VertexOutput vertexMain(VertexInput input)
{
    VertexOutput output;
    
    float s = sin(theta);
    float c = cos(theta);
    
    float2 rotated = float2(
        c * input.position.x - s * input.position.y,
        s * input.position.x + c * input.position.y
    );
    
    output.position = float4(rotated, 0.0, 1.0);
    
    output.color = input.color;
    
    return output;
}

[shader("fragment")]
float4 fragmentMain(VertexOutput input): SV_Target
{
    return float4(input.color, 1.0);
}