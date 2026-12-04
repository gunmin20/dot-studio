// Keep the model's output small and unambiguous. MCP retains the richer tool API.
export function generationSchema(project) {
  return {
    type: 'object', additionalProperties: false, required: ['rectangles'],
    properties: { rectangles: {
      type: 'array', minItems: 1, maxItems: 48,
      items: {
        type: 'object', additionalProperties: false,
        required: ['x', 'y', 'width', 'height', 'color'],
        properties: {
          x: { type: 'integer', minimum: 0, maximum: project.width - 1 },
          y: { type: 'integer', minimum: 0, maximum: project.height - 1 },
          width: { type: 'integer', minimum: 1, maximum: project.width },
          height: { type: 'integer', minimum: 1, maximum: project.height },
          color: { enum: [...new Set(project.palette.map(c => c.toUpperCase())), null] }
        }
      }
    }}
  };
}

export function toOperations(value, project, layer) {
  if (!value || !Array.isArray(value.rectangles) || value.rectangles.length < 1 || value.rectangles.length > 48)
    throw Error('rectangles must contain 1 to 48 rectangles.');
  return value.rectangles.map((r, index) => {
    if (!r || !['x', 'y', 'width', 'height'].every(k => Number.isInteger(r[k])))
      throw Error(`Rectangle ${index}: x, y, width and height are all required integers.`);
    if (r.x < 0 || r.y < 0 || r.width < 1 || r.height < 1 || r.x + r.width > project.width || r.y + r.height > project.height)
      throw Error(`Rectangle ${index}: x+width must be <= ${project.width}; y+height must be <= ${project.height}.`);
    const color = r.color === null ? null : String(r.color).toUpperCase();
    if (color !== null && !project.palette.some(c => c.toUpperCase() === color))
      throw Error(`Rectangle ${index}: color must be one of ${project.palette.join(',')}.`);
    return { type: 'rect', layer, x: r.x, y: r.y, width: r.width, height: r.height, color, filled: true };
  });
}

function compactLayer(project, layer) {
  const runs = [];
  const pixels = project.layers[layer].pixels;
  for (let y = 0; y < project.height; y++) {
    for (let x = 0; x < project.width;) {
      const color = pixels[y * project.width + x];
      let end = x + 1;
      while (end < project.width && pixels[y * project.width + end] === color) end++;
      if (color !== null) runs.push([x, y, end - x, color]);
      x = end;
    }
  }
  // Avoid silently truncating an artwork that the model is supposed to edit.
  if (runs.length > 512) throw Error('현재 레이어가 너무 복잡합니다. 새 빈 레이어를 추가한 뒤 AI 생성을 실행하세요.');
  return JSON.stringify(runs);
}

export async function generateDrawing(project, request, { fetchImpl = fetch, applyResult } = {}) {
  if (!Number.isInteger(request.layer) || !project.layers[request.layer]) throw Error('선택한 레이어가 없습니다.');
  const model = String(request.model || '').trim();
  if (!model || /:cloud$|-cloud$/.test(model)) throw Error('설치한 로컬 모델 이름을 입력하세요. 예: qwen2.5-coder:7b');
  let tags;
  try {
    const response = await fetchImpl('http://127.0.0.1:11434/api/tags', {signal: AbortSignal.timeout(5000)});
    if (!response.ok) throw Error(`HTTP ${response.status}`);
    tags = await response.json();
  } catch { throw Error('Ollama에 연결할 수 없습니다. Ollama 앱을 실행한 뒤 다시 시도하세요. (127.0.0.1:11434)'); }
  const found = tags.models?.find(m => m.name === model || m.name === model + ':latest');
  if (!found || found.remote_host || found.remote_model) throw Error(`설치된 로컬 모델을 찾을 수 없습니다: ${model}. Ollama의 모델 이름을 확인하세요.`);
  const prompt = `Create a small, recognizable pixel-art illustration on a ${project.width} by ${project.height} canvas. User request: ${request.prompt}
Return ONLY a JSON object with a "rectangles" array. Use 8 to 16 filled rectangles, ordered back to front. First draw a large solid body (at least one third of canvas width and height), then smaller details on top. Do NOT output a diagonal line of colored squares or one sample of every palette color. Select only 3 to 5 colors. Each rectangle MUST contain x,y,width,height,color. Use width=1,height=1 for a single pixel. Use a coherent silhouette, a dark outline and a few contrasting details. Do not paint a background unless requested.
Coordinates start at the top-left (0,0). x+width <= ${project.width}, y+height <= ${project.height}. All coordinates and sizes are integers. Colors must be exactly ${project.palette.map(c => c.toUpperCase()).join(', ')} or null to erase.
A rectangle is a solid painted area, NOT an outline. Overlap rectangles to build recognizable silhouettes. A small spacecraft can have a central tall body, a nose above it, two fins at its lower sides, a window over its body, and flame below it. Adapt this layout to the user request.
Valid output example: {"rectangles":[{"x":2,"y":2,"width":4,"height":3,"color":"${project.palette[0].toUpperCase()}"}]}
Current selected layer as horizontal runs [x,y,width,color] (empty means transparent): ${compactLayer(project, request.layer)}
Preserve existing pixels unless the user asks to replace or erase them. Do not include layer, type, explanations or markdown.`;
  const deadline = Date.now() + 290000;
  let correction = '';
  for (let attempt = 0; attempt < 2; attempt++) {
    const remaining = deadline - Date.now();
    if (remaining <= 0) throw Error('생성 시간이 초과되었습니다. 더 단순한 그림으로 다시 시도하세요.');
    let response;
    try {
      response = await fetchImpl('http://127.0.0.1:11434/api/generate', {
        method: 'POST', headers: {'Content-Type': 'application/json'},
        body: JSON.stringify({model: found.name, prompt: prompt + correction, format: generationSchema(project), stream: false,
          options: {temperature: 0.2, num_predict: 4096, num_ctx: 8192}}),
        signal: AbortSignal.timeout(remaining)
      });
    } catch (error) {
      if (error.name === 'TimeoutError' || error.name === 'AbortError') throw Error('생성 시간이 초과되었습니다. 더 단순한 그림으로 다시 시도하세요.');
      throw Error('Ollama와 연결이 끊겼습니다. Ollama 실행 상태를 확인하세요.');
    }
    if (!response.ok) throw Error(`Ollama 생성 오류 (${response.status}): ${(await response.text()).slice(0,300)}`);
    const data = await response.json();
    let operations;
    try {
      if (data.done_reason === 'length') throw Error('Output exceeded token limit. Use at most 12 rectangles.');
      operations = toOperations(JSON.parse(data.response), project, request.layer);
    } catch (error) {
      if (attempt === 1) throw Error(`AI가 규격에 맞는 그림을 만들지 못했습니다. 요청을 단순하게 바꿔주세요. 기존 그림은 보존되었습니다. (${error.message})`);
      correction = `\nYour last response was invalid: ${error.message}\nGenerate the whole drawing again with no more than 12 rectangles. Include all five required fields for EVERY rectangle. Check the canvas bounds carefully.`;
      continue;
    }
    // Commit only after validation; revision conflicts must not trigger regeneration.
    await applyResult(operations);
    return operations.length;
  }
}
