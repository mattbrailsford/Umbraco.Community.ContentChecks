import js from '@eslint/js';
import tseslint from 'typescript-eslint';
import litPlugin from 'eslint-plugin-lit';
import eslintConfigPrettier from 'eslint-config-prettier';

export default [
    { ignores: ['src/api/**', 'dist/**', 'public/**', 'scripts/**', 'vite.config.ts', 'eslint.config.js'] },
    js.configs.recommended,
    ...tseslint.configs.recommended,
    litPlugin.configs['flat/recommended'],
    {
        rules: {
            // A leading underscore marks an argument that's unused on purpose (interface signatures).
            '@typescript-eslint/no-unused-vars': ['error', { argsIgnorePattern: '^_' }],
        },
    },
    // Last, so ESLint and Prettier don't fight over formatting.
    eslintConfigPrettier,
];
