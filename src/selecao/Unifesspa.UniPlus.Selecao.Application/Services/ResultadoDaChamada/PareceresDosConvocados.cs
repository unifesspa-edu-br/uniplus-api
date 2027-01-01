namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Services.Resultados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>Um motivo do parecer, com o texto que o edital publicou e os itens do edital descumpridos.</summary>
internal sealed record MotivoDoResultado(MotivoDeDecisaoDoProcesso Motivo, IReadOnlyList<string> ItensDoEdital)
{
    public override string ToString() => nameof(MotivoDoResultado);
}

/// <summary>
/// Lê e decifra os pareceres que valem para as análises de uma página, todos juntos, com o texto dos motivos na versão que a chamada fixou.
/// Só o chama quem já decidiu e registrou o acesso a dado sensível.
/// </summary>
public sealed class LeituraDosPareceresDosConvocados(
    IAvaliacoesDaConvocacaoRepository avaliacoes, ICifradorDoParecer cifrador, IMotivoDeDecisaoDoProcessoRepository motivos)
{
    internal async Task<PareceresDosConvocados> LerAsync(
        ChamadaLocalizada chamada, IEnumerable<AnaliseDoConvocado> analises, CancellationToken cancellationToken)
    {
        AnaliseDoConvocado[] lidas = [.. analises];
        Guid[] ids = [.. lidas.Select(static analise => analise.ParecerVigenteId).OfType<Guid>()];
        Guid processoId = chamada.Origem.ProcessoId;
        int numeroDaVersao = chamada.Versao.Congelada.NumeroVersao;
        bool temMotivoDaFalta = lidas.Any(static analise => analise.Falta?.MotivoId is not null);
        return await LerAsync(processoId, numeroDaVersao, ids, temMotivoDaFalta, cancellationToken).ConfigureAwait(false);
    }

    internal async Task<IReadOnlyList<MotivoNaLista>> MotivosDaFaltaDeEnvioAsync(ChamadaLocalizada chamada, CancellationToken cancellationToken)
    {
        IReadOnlyList<MotivoDeDecisaoDoProcesso> publicados = await motivos.ListarDaVersaoPublicadaAsync(
            chamada.Origem.ProcessoId, chamada.Versao.Congelada.NumeroVersao, cancellationToken).ConfigureAwait(false) ?? [];
        HashSet<LugarDaDecisao> lugares = LugaresDaAnaliseDocumentalDoItem.De(
            chamada.Versao.Lida.Configuracao, chamada.Versao.Congelada.Id, chamada.Produto);
        MotivoNaLista[] escolhidos = [.. ResultadoDeQuemNaoEnviou.Motivos(publicados, lugares)
            .Select(static motivo => new MotivoNaLista(motivo.Descricao, []))];
        return escolhidos.Length > 0 ? escolhidos : [new(OrigemDoResultadoDaAvaliacao.SemEnvio.Rotulo(), [])];
    }

    internal async Task<PareceresDosConvocados> LerAsync(
        Guid processoId, int numeroDaVersao, IEnumerable<Guid> parecerIds, CancellationToken cancellationToken)
        => await LerAsync(processoId, numeroDaVersao, parecerIds, false, cancellationToken).ConfigureAwait(false);

    private async Task<PareceresDosConvocados> LerAsync(Guid processoId, int numeroDaVersao,
        IEnumerable<Guid> parecerIds, bool temMotivoDaFalta, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. parecerIds.Distinct()];
        if (ids.Length == 0 && !temMotivoDaFalta)
        {
            return new([], []);
        }

        IReadOnlyList<ParecerDaBanca> gravados = ids.Length == 0 ? []
            : await avaliacoes.ListarPareceresAsync(ids, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<DecisoesDoParecer> decisoes = ids.Length == 0 ? []
            : await cifrador.DecifrarDecisoesAsync(gravados, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<MotivoDeDecisaoDoProcesso>? daVersao = await motivos.ListarDaVersaoPublicadaAsync(
            processoId, numeroDaVersao, cancellationToken).ConfigureAwait(false);

        return new(decisoes, daVersao ?? []);
    }
}

/// <summary>Os pareceres já decifrados de uma página e os motivos que o edital deu a cada fase ou etapa.</summary>
internal sealed class PareceresDosConvocados(IReadOnlyList<DecisoesDoParecer> pareceres, IReadOnlyList<MotivoDeDecisaoDoProcesso> daVersao)
{
    private readonly Dictionary<Guid, DecisoesDoParecer> _porId = pareceres.ToDictionary(static parecer => parecer.Conteudo.ParecerId);
    private readonly ILookup<Guid, MotivoDeDecisaoDoProcesso> _motivos = daVersao.ToLookup(static motivo => motivo.MotivoDeDecisaoOrigemId);

    internal bool Deferido(Guid parecerId) => _porId[parecerId].Conteudo.Deferida;

    internal IReadOnlyList<MotivoDoResultado> MotivoDaFalta(Guid? motivoId, LugarDaDecisao lugar) =>
        motivoId is { } id ? [new MotivoDoResultado(Publicado(id, lugar), [])] : [];

    /// <summary>
    /// Os motivos dos documentos não aceitos, cada um uma vez, com os itens do edital de todos os documentos que o têm; sem nenhum
    /// documento não aceito, o motivo do parecer, com os itens que o próprio parecer cita.
    /// </summary>
    internal IReadOnlyList<MotivoDoResultado> Motivos(Guid parecerId, LugarDaDecisao lugar)
    {
        DecisoesDoParecer parecer = _porId[parecerId];
        MotivoDoResultado[] dosDocumentos = [.. parecer.Documentos
            .Where(static documento => documento is { Resultado: ResultadoDoItemDoParecer.NaoAceito, MotivoId: not null })
            .GroupBy(static documento => documento.MotivoId!.Value)
            .Select(doMotivo => new MotivoDoResultado(
                Publicado(doMotivo.Key, lugar), [.. doMotivo.SelectMany(static documento => documento.ItensDoEdital).Distinct(StringComparer.Ordinal)]))];

        return (dosDocumentos, parecer.Conteudo.MotivoId) switch
        {
            ({ Length: > 0 }, _) => dosDocumentos,
            (_, { } doParecer) => [new MotivoDoResultado(Publicado(doParecer, lugar), parecer.Conteudo.ItensDoEdital)],
            _ => [],
        };
    }

    // O mesmo motivo pode ter sido escolhido para vários lugares, cada um com a sua descrição. O parecer só é aceito com motivo do
    // lugar, na versão, que não muda: não achar é erro de programa.
    private MotivoDeDecisaoDoProcesso Publicado(Guid motivoId, LugarDaDecisao lugar) =>
        _motivos[motivoId].FirstOrDefault(motivo => motivo.Lugar == lugar)
        ?? throw new InvalidOperationException("O motivo do parecer não está entre os que o edital publicou para o lugar.");
}
