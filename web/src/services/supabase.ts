import { createClient } from '@supabase/supabase-js';

// The anon key is public by design; Row Level Security allows read-only access.
export const supabase = createClient(
  import.meta.env.VITE_SUPABASE_URL,
  import.meta.env.VITE_SUPABASE_ANON_KEY,
  // Content lives in the "api" schema, which must be an exposed schema in Supabase.
  { db: { schema: 'api' } },
);
