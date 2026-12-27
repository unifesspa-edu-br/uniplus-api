namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um julgamento com a versão do edital que o rege, para saber quem avaliou a pessoa na decisão contestada.</summary>
internal sealed record DecisaoAConferir(JulgamentoDeRecurso Julgamento, Guid VersaoRegenteId, ConfiguracaoPublicada Configuracao);
