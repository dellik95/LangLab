import { ApplicationRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap } from '@angular/router';
import { BehaviorSubject, of } from 'rxjs';
import { vi } from 'vitest';
import { SystemOperationsApiService } from '../../../core/admin/system-operations-api.service';
import { BillingApiService } from '../../../core/billing/billing-api.service';
import { AdminAiApiService } from '../ai/admin-ai-api.service';
import { AdminSettingsPage } from './admin-settings-page';

function setup(initialTab = 'config') {
  const params = new BehaviorSubject(convertToParamMap({ tab: initialTab }));
  const sysApi = {
    getSystemHealth: vi.fn(() =>
      of({
        overallStatus: 'Healthy',
        checkedAtUtc: '2026-12-25T10:00:00Z',
        dependencies: [
          { name: 'SQL Server', status: 'Healthy', latencyMs: 5, detail: 'Connected' },
        ],
      }),
    ),
    listSystemSettings: vi.fn(() =>
      of([
        {
          key: 'ai.monthly_cap',
          category: 'AI',
          displayValue: '50',
          isSecret: false,
          version: 1,
          updatedAtUtc: '2026-12-25T10:00:00Z',
        },
        {
          key: 'smtp.api_key',
          category: 'Email',
          displayValue: '****',
          isSecret: true,
          version: 2,
          updatedAtUtc: '2026-12-25T10:00:00Z',
        },
      ]),
    ),
    updateSystemSetting: vi.fn((key: string, value: string, version: number) =>
      of({
        key,
        category: 'AI',
        displayValue: value,
        isSecret: false,
        version: version + 1,
        updatedAtUtc: '2026-12-25T10:05:00Z',
      }),
    ),
    listFeatureFlags: vi.fn(() =>
      of([
        {
          key: 'ai.tutor.enabled',
          scope: 'Global',
          targetLanguage: null,
          enabled: true,
          description: 'Enable AI Tutor',
          version: 1,
          updatedAtUtc: '2026-12-25T10:00:00Z',
        },
      ]),
    ),
    updateFeatureFlag: vi.fn((key: string, enabled: boolean, version: number) =>
      of({
        key,
        scope: 'Global',
        targetLanguage: null,
        enabled,
        description: 'Enable AI Tutor',
        version: version + 1,
        updatedAtUtc: '2026-12-25T10:05:00Z',
      }),
    ),
  };

  const aiApi = {
    getRuntimeConfig: vi.fn(() =>
      of({
        activeProvider: 'Ollama',
        defaultModel: 'langlab-chat',
        region: 'local',
        enforceEuResidency: true,
        allowRequestModelOverride: false,
        isLocalInference: true,
        timeoutSeconds: 300,
        defaultMonthlySpendCapUsd: 25,
        embeddingProvider: 'Ollama',
        embeddingModel: 'langlab-embed',
        providers: [
          {
            name: 'Ollama',
            isActive: true,
            isConfigured: true,
            isLocal: true,
            defaultModel: 'langlab-chat',
            region: 'local',
            endpointConfigured: true,
            reachable: true,
          },
        ],
        models: [
          {
            provider: 'Ollama',
            model: 'langlab-chat',
            label: 'LangLab Chat',
            inputPricePer1kTokensUsd: 0,
            outputPricePer1kTokensUsd: 0,
            isInstalledLocally: true,
            isConfiguredDefault: true,
            isRecommended: true,
          },
        ],
      }),
    ),
    listAgents: vi.fn(() =>
      of([
        {
          agentKey: 'tutor',
          isEnabled: true,
          activeVersionId: 'v1',
          activeVersion: 1,
          provider: 'Ollama',
          model: 'langlab-chat',
          promptVersion: 'tutor-v1',
          schemaVersion: '1.0',
          temperature: 0.3,
          maxOutputTokens: 700,
          timeoutSeconds: 30,
          status: 'Published',
          evalStatus: 'Passed',
          evalPassRate: 1,
          publishedAtUtc: '2026-12-25T10:00:00Z',
          totalVersions: 1,
          hasRollbackTarget: false,
          latestDraftVersionId: null,
        },
      ]),
    ),
    toggleAgent: vi.fn((agentKey: string, isEnabled: boolean) => of({ agentKey, isEnabled })),
  };

  const billingApi = {
    getAdminBillingOverview: vi.fn(() =>
      of({
        paymentProvider: 'Disabled',
        totalActiveSubscriptions: 0,
        totalPaidRevenueCents: 0,
        plans: [],
        recentInvoices: [],
      }),
    ),
  };

  const navigate = vi.fn();
  TestBed.configureTestingModule({
    imports: [AdminSettingsPage],
    providers: [
      { provide: Router, useValue: { navigate, createUrlTree: () => ({}), serializeUrl: () => '' } },
      {
        provide: ActivatedRoute,
        useValue: { snapshot: { queryParamMap: params.value }, queryParamMap: params },
      },
      { provide: SystemOperationsApiService, useValue: sysApi },
      { provide: AdminAiApiService, useValue: aiApi },
      { provide: BillingApiService, useValue: billingApi },
    ],
  });

  const fixture = TestBed.createComponent(AdminSettingsPage);
  const stabilize = async () => {
    fixture.detectChanges();
    await TestBed.inject(ApplicationRef).whenStable();
    fixture.detectChanges();
  };

  return { fixture, params, sysApi, aiApi, billingApi, navigate, stabilize };
}

it('loads platform configuration and feature flags on the config tab', async () => {
  const { fixture, sysApi, aiApi, billingApi, stabilize } = setup('config');
  await stabilize();

  expect(sysApi.listSystemSettings).toHaveBeenCalledOnce();
  expect(sysApi.listFeatureFlags).toHaveBeenCalledOnce();
  expect(aiApi.getRuntimeConfig).not.toHaveBeenCalled();
  expect(billingApi.getAdminBillingOverview).not.toHaveBeenCalled();

  const text = fixture.nativeElement.textContent as string;
  expect(text).toContain('ai.monthly_cap');
  expect(text).toContain('••••••••');
  expect(text).toContain('ai.tutor.enabled');
});

it('loads AI runtime catalog and agents on the ai tab', async () => {
  const { fixture, aiApi, stabilize } = setup('ai');
  await stabilize();

  expect(aiApi.getRuntimeConfig).toHaveBeenCalledOnce();
  expect(aiApi.listAgents).toHaveBeenCalledOnce();

  const text = fixture.nativeElement.textContent as string;
  expect(text).toContain('Ollama');
  expect(text).toContain('langlab-chat');
  expect(text).toContain('tutor');
});
