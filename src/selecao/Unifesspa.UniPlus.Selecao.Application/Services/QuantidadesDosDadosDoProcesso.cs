namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Leituras;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// A quantidade de valores de cada dado que as condições do processo citam, de onde vem o sentido do rótulo do operador na
/// resposta. Há duas origens, e o processo escolhe uma só: o processo em rascunho lê o catálogo vivo, e o processo publicado
/// lê a versão que congelou e nunca o catálogo, porque o parâmetro vinculado ao edital não muda retroativamente.
/// </summary>
internal static class QuantidadesDosDadosDoProcesso
{
    /// <summary>
    /// A quantidade dos dados que a leitura do processo cita, da origem que o processo tem: a versão vigente quando já foi
    /// publicado, o catálogo vivo quando ainda é rascunho. A versão que o codec não lê recusa a leitura, em vez de cair no
    /// catálogo de hoje.
    /// </summary>
    public static async Task<Result<QuantidadesDosDadosCitados>> DoProcessoAsync(
        ProcessoSeletivo processo,
        IProcessoSeletivoRepository processoSeletivoRepository,
        IFatoCandidatoReader fatoCandidatoReader,
        IRegistroCodecsEnvelope registroCodecs,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(processo);
        ArgumentNullException.ThrowIfNull(processoSeletivoRepository);
        ArgumentNullException.ThrowIfNull(registroCodecs);

        VersaoConfiguracao? vigente = await processoSeletivoRepository.ObterVersaoAtualAsync(processo.Id, cancellationToken).ConfigureAwait(false);
        return vigente is null
            ? Result<QuantidadesDosDadosCitados>.Success(
                await DoCatalogoAsync(fatoCandidatoReader, FatosCitadosNoProcesso.De(processo), cancellationToken).ConfigureAwait(false))
            : DaVersaoVigente(vigente, registroCodecs);
    }

    private static Result<QuantidadesDosDadosCitados> DaVersaoVigente(VersaoConfiguracao vigente, IRegistroCodecsEnvelope registroCodecs)
    {
        Result<EnvelopeReidratado> envelope = registroCodecs.Reidratar(vigente);
        return envelope.IsFailure
            ? Result<QuantidadesDosDadosCitados>.Failure(envelope.Error!)
            : Result<QuantidadesDosDadosCitados>.Success(DaVersao(envelope.Value!));
    }

    /// <summary>Do catálogo vivo, só dos dados citados.</summary>
    public static async Task<QuantidadesDosDadosCitados> DoCatalogoAsync(
        IFatoCandidatoReader fatoCandidatoReader, IEnumerable<string> dadosCitados, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fatoCandidatoReader);
        ArgumentNullException.ThrowIfNull(dadosCitados);

        string[] codigos = [.. dadosCitados.Distinct(StringComparer.Ordinal)];
        return codigos.Length == 0
            ? new(new Dictionary<string, QuantidadeDeValores>())
            : new(await fatoCandidatoReader.ListarQuantidadesPorCodigoAsync(codigos, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>Do catálogo que o comando de rascunho já leu, sem nova leitura.</summary>
    public static QuantidadesDosDadosCitados DoCatalogo(IEnumerable<FatoCandidatoView> catalogo)
    {
        ArgumentNullException.ThrowIfNull(catalogo);
        return new(catalogo.ToDictionary(static f => f.Codigo, static f => f.CardinalidadeValor, StringComparer.Ordinal));
    }

    /// <summary>
    /// Da versão publicada: o dado coletado pelo tipo de campo do item congelado, o dado derivado pela cardinalidade
    /// congelada dele e o dado citado só num gatilho de documento pela do metadado congelado.
    /// </summary>
    public static QuantidadesDosDadosCitados DaVersao(EnvelopeReidratado envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        return new(DosItensColetados(envelope)
            .Concat(envelope.DadosDeCatalogo.FatosDerivadosCongelados!.Select(static d => KeyValuePair.Create(d.Key, d.Value.Cardinalidade)))
            .Concat((envelope.DadosDeCatalogo.MetadadosFatosCongelados ?? new Dictionary<string, MetadadoFatoCongelado>())
                .Select(static m => KeyValuePair.Create(m.Key, m.Value.Cardinalidade)))
            .GroupBy(static par => par.Key, StringComparer.Ordinal)
            .ToDictionary(static g => g.Key, static g => g.First().Value, StringComparer.Ordinal));
    }

    private static IEnumerable<KeyValuePair<string, QuantidadeDeValores>> DosItensColetados(EnvelopeReidratado envelope) =>
        ItensColetados(envelope).Select(static i => KeyValuePair.Create(i.FatoCodigo, CoerenciaDoCampo.QuantidadeDoCampo(i.TipoDeCampo)));

    private static IEnumerable<FatoColetado> ItensColetados(EnvelopeReidratado envelope) =>
        envelope.Configuracao.Coleta.Itens.Concat(envelope.Configuracao.Coleta.GruposColetados.SelectMany(static g => g.Subitens));
}
