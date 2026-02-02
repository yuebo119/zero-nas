import { NextResponse } from 'next/server';

/**
 * 健康检查 API 路由
 * 用于检测前端服务是否正常运行
 */
export async function GET() {
  return NextResponse.json({
    status: 'healthy',
    timestamp: new Date().toISOString(),
    version: process.env.npm_package_version || '1.0.0',
  });
}
