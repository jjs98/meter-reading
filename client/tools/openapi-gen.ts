import path from 'path';

import { OpenApiGenerator } from '@goast/core';
import {
  TypeScriptAngularServicesGenerator,
  TypeScriptModelsGenerator,
} from '@goast/typescript';

export async function main(): Promise<void> {
  await new OpenApiGenerator({
    outputDir: path.join(import.meta.dirname, '../src/app/api'),
  })
    .useType(TypeScriptModelsGenerator, {
      typeNameCasing: { casing: 'pascal' },
      immutableTypes: false,
    })
    .useType(TypeScriptAngularServicesGenerator, { provideKind: 'provide-fn' })
    .parseAndGenerate(path.join(import.meta.dirname, './openapi.json'));
}

main();
