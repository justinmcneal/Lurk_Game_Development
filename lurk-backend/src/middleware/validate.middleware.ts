import { Request, Response, NextFunction } from 'express';
import { ZodSchema, ZodError } from 'zod';

/**
 * Middleware to validate request (body, params, query) against a Zod schema
 * Schema should use shape: { body?: {...}, params?: {...}, query?: {...} }
 */
export function validate(schema: ZodSchema) {
  return (req: Request, res: Response, next: NextFunction): void => {
    try {
      const toValidate: Record<string, any> = {};
      
      // Collect data to validate based on what the schema expects
      if (schema instanceof Object && 'shape' in schema) {
        const schemaShape = (schema as any).shape;
        
        if ('params' in schemaShape) {
          toValidate.params = req.params;
        }
        if ('query' in schemaShape) {
          toValidate.query = req.query;
        }
        if ('body' in schemaShape) {
          toValidate.body = req.body;
        }
      }
      
      // If schema doesn't have shape property, try to parse the entire request
      // (fallback for direct object schemas)
      const dataToValidate = Object.keys(toValidate).length > 0 
        ? schema.parse(toValidate)
        : schema.parse(req.body);
      
      // Update request objects with validated data
      if ('params' in dataToValidate) {
        req.params = dataToValidate.params;
      }
      if ('query' in dataToValidate) {
        req.query = dataToValidate.query;
      }
      if ('body' in dataToValidate) {
        req.body = dataToValidate.body;
      }
      
      next();
    } catch (error) {
      if (error instanceof ZodError) {
        const errors = error.errors.map(e => ({
          field: e.path.join('.'),
          message: e.message,
        }));
        
        res.status(400).json({
          success: false,
          error: 'Validation failed',
          details: errors,
        });
        return;
      }
      
      res.status(400).json({
        success: false,
        error: 'Invalid request format',
      });
    }
  };
}
