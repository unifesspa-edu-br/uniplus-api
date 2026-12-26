namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os envios que valem para um cadastro. A resposta e o documento vigentes são um só por inscrição, venham de que envio vierem (ADR-0187):
/// o formulário já enviado numa convocação não se envia de novo em outra, e continua valendo nela.
/// </summary>
internal sealed class EnviosDoCadastro
{
    private readonly Guid _convocacaoId;
    private readonly FormularioEnviado[] _formularios;
    private readonly FormularioEnviado[] _alcancados;
    private readonly ComprovanteDoEnvio[] _comprovantes;

    /// <param name="envios">Os envios lidos, de uma ou mais inscrições.</param>
    /// <param name="inscricaoId">A inscrição do cadastro.</param>
    /// <param name="convocacaoId">A convocação do cadastro.</param>
    /// <param name="alcancados">Os códigos dos formulários cujas respostas a etapa usa.</param>
    /// <param name="obrigatorios">Os códigos dos formulários obrigatórios da fase da chamada.</param>
    internal EnviosDoCadastro(
        EnviosDasInscricoes envios, Guid inscricaoId, Guid convocacaoId, IReadOnlySet<string> alcancados, IReadOnlySet<string> obrigatorios)
    {
        _convocacaoId = convocacaoId;
        _formularios = [.. envios.Formularios.Where(formulario => formulario.InscricaoId == inscricaoId)];
        _comprovantes = [.. EnviosDasInscricoes.DoMaisRecente(envios.Comprovantes.Where(comprovante => comprovante.InscricaoId == inscricaoId))];
        _alcancados = [.. _formularios.Where(formulario => alcancados.Contains(formulario.FormularioCodigo))];
        FormulariosRespondidos = _alcancados.Select(static formulario => formulario.FormularioCodigo).ToHashSet(StringComparer.Ordinal);
        ComprovantesDaConvocacao = [.. EnviosDasInscricoes.DoMaisRecente(envios.ComprovantesDaConvocacao(inscricaoId, convocacaoId))
            .DistinctBy(static comprovante => comprovante.FormularioCodigo, StringComparer.Ordinal)];
        PrimeiroEnvio = IdadeNoEnvioDaHabilitacao.PrimeiroEnvio(obrigatorios, _formularios.Where(formulario => formulario.ConvocacaoId == convocacaoId)
            .Select(static formulario => (formulario.FormularioCodigo, (DateTimeOffset?)formulario.EnviadoEm)));
    }

    /// <summary>Os códigos dos formulários que a etapa alcança e que já foram enviados, na inscrição ou em qualquer convocação dela.</summary>
    internal IReadOnlySet<string> FormulariosRespondidos { get; }

    /// <summary>O primeiro envio de formulário obrigatório nesta convocação, que o novo envio não muda; nulo quando nenhum foi enviado.</summary>
    internal DateTimeOffset? PrimeiroEnvio { get; }

    /// <summary>O comprovante mais recente de cada formulário enviado nesta convocação.</summary>
    internal IReadOnlyList<ComprovanteDoEnvio> ComprovantesDaConvocacao { get; }

    /// <summary>O envio mais recente desta convocação; nulo quando nenhum formulário foi enviado.</summary>
    internal DateTimeOffset? EnviadoEm => ComprovantesDaConvocacao.Count == 0 ? null : ComprovantesDaConvocacao.Max(static comprovante => comprovante.Instante);

    /// <summary>Os envios de onde se leem as respostas: os de <see cref="FormulariosRespondidos"/>.</summary>
    internal IReadOnlySet<Guid> ComAsRespostas => _alcancados.Select(static formulario => formulario.PreenchimentoId).ToHashSet();

    /// <summary>Quando foi o último dos envios de <see cref="ComAsRespostas"/>; nulo quando nenhum tem comprovante.</summary>
    internal DateTimeOffset? RespondidoEm => Array.Find(_comprovantes, comprovante => Array.Exists(_alcancados, formulario => EhDoEnvio(comprovante, formulario)))?.Instante;

    /// <summary>O comprovante mais recente de cada envio cujas respostas a leitura usa, de qualquer convocação.</summary>
    internal IEnumerable<ComprovanteDoEnvio> ComprovantesDasRespostas => _comprovantes
        .Where(comprovante => Array.Exists(_alcancados, formulario => EhDoEnvio(comprovante, formulario)))
        .DistinctBy(static comprovante => (comprovante.ConvocacaoId, comprovante.FormularioCodigo));

    /// <summary>
    /// O vínculo ativo de graduação que o envio usou: o do comprovante mais recente desta convocação que o traz. O de outra convocação não
    /// serve, porque a consulta se faz de novo em cada chamada. Nulo não quer dizer que a pessoa não tenha vínculo.
    /// </summary>
    internal VinculoVerificado? Vinculo => ComprovantesDaConvocacao
        .Select(static comprovante => comprovante.Vinculo).FirstOrDefault(static vinculo => vinculo is not null);

    /// <summary>
    /// O vínculo com que se avaliam os documentos de um formulário: o do comprovante dele nesta convocação, ainda que sem resposta. Para o
    /// formulário que não foi enviado nela, vale o da convocação.
    /// </summary>
    internal VinculoVerificado? VinculoDe(string formularioCodigo) =>
        ComprovantesDaConvocacao.FirstOrDefault(comprovante => string.Equals(comprovante.FormularioCodigo, formularioCodigo, StringComparison.Ordinal))
            is { } doFormulario ? doFormulario.Vinculo : Vinculo;

    /// <summary>O comprovante mais recente do envio informado.</summary>
    internal ComprovanteDoEnvio ComprovanteDe(Guid preenchimentoId)
    {
        FormularioEnviado formulario = _formularios.Single(enviado => enviado.PreenchimentoId == preenchimentoId);
        return Array.Find(_comprovantes, comprovante => EhDoEnvio(comprovante, formulario))
            ?? throw new InvalidOperationException($"O envio {preenchimentoId} não tem comprovante; a convocação do cadastro é {_convocacaoId}.");
    }

    // O comprovante da inscrição vale para todos os formulários dela.
    private static bool EhDoEnvio(ComprovanteDoEnvio comprovante, FormularioEnviado formulario) => comprovante.ConvocacaoId == formulario.ConvocacaoId
        && (formulario.ConvocacaoId is null || comprovante.FormularioCodigo == formulario.FormularioCodigo);
}
