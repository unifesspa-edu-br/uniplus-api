namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using System.Text.Json;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

/// <summary>
/// O endereço para onde vai o aviso: o e-mail informado na inscrição. Sem endereço válido, a sessão continua marcada, e a falta do
/// aviso fica registrada só com a participação.
/// </summary>
public sealed partial class DestinatarioDoAvisoDaSessao(
    ILeitorDasRespostasDasInscricoes respostas, MetricasDoAvisoDaSessao metricas, ILogger<DestinatarioDoAvisoDaSessao> logger)
{
    private static readonly RespostasPedidas SoOEmail = new(
        new HashSet<string>(StringComparer.Ordinal) { ConjuntoBasicoDaInscricao.Email },
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal));

    internal async Task<Email?> LerAsync(ParticipacaoParaAvisar participacao, CancellationToken cancellationToken)
    {
        IReadOnlyList<RespostasLidas> lidas = await respostas
            .LerAsync([participacao.InscricaoId], SoOEmail, cancellationToken).ConfigureAwait(false);
        Email? endereco = lidas.Select(Endereco).SingleOrDefault();
        if (endereco is null)
        {
            metricas.SemEndereco();
            LogSemEndereco(logger, participacao.ParticipacaoId);
        }

        return endereco;
    }

    private static Email? Endereco(RespostasLidas lida) =>
        lida.Formulario.Preenchimento.Respostas.TryGetValue(ConjuntoBasicoDaInscricao.Email, out JsonElement resposta)
        && resposta.ValueKind == JsonValueKind.String && Email.Criar(resposta.GetString()) is { IsSuccess: true } email
            ? email.Value
            : null;

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "A sessão da participação {ParticipacaoId} não foi avisada por e-mail: não há endereço válido na inscrição.")]
    private static partial void LogSemEndereco(ILogger logger, Guid participacaoId);
}
