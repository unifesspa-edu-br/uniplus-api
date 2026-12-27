namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O cadastro que alguém abriu, com a banca como ela está na versão da configuração que a chamada segue.</summary>
/// <param name="Versao">A versão que a chamada segue; a retificação posterior não a muda.</param>
/// <param name="Banca">A banca nessa versão.</param>
/// <param name="Encaminhamento">A convocação que a banca recebeu.</param>
internal sealed record CadastroNaVersao(ConfiguracaoVigente Versao, BancaDaEtapa Banca, EncaminhamentoDaConvocacao Encaminhamento);

/// <summary>A banca que confere e pede reenvio, com os motivos que ela pode escolher.</summary>
internal sealed record PreAnaliseDoCadastro(BancaDaEtapa Banca, IReadOnlyList<MotivoParaDecidirDto> Motivos);

/// <summary>O que a banca usa para decidir um cadastro.</summary>
internal sealed record ConteudoDoCadastro(
    IReadOnlyList<MotivoParaDecidirDto> Motivos, IReadOnlyList<ItemAConferirDto> ItensDeConferencia, ItensDoCadastro Documentos)
{
    /// <summary>A escolha da lista de conferência de que os itens saíram; nula quando eles são os do edital ou não há lista.</summary>
    internal required Guid? EscolhaDaListaId { get; init; }

    /// <summary>O que a pessoa candidata declarou e a etapa analisa.</summary>
    internal required IReadOnlyList<SecaoDeclaradaDto> DadosDeclarados { get; init; }

    /// <summary>Os dados calculados pelo sistema que a etapa analisa, por pessoa.</summary>
    internal required IReadOnlyList<DadosCalculadosDaPessoaDto> DadosCalculados { get; init; }

    /// <summary>Os mesmos motivos, como a conferência do parecer os compara.</summary>
    internal IReadOnlyList<MotivoDoParecer> MotivosDoParecer() => ComoMotivosDoParecer(Motivos);

    internal static IReadOnlyList<MotivoDoParecer> ComoMotivosDoParecer(IReadOnlyList<MotivoParaDecidirDto> motivos) =>
        [.. motivos.Select(static motivo => new MotivoDoParecer(motivo.MotivoDeDecisaoId, Sentido(motivo)))];

    internal IReadOnlyList<string> ChavesDeConferencia() => [.. ItensDeConferencia.Select(static item => item.Chave)];

    /// <summary>As chaves dos itens que a pessoa não vê por falta de permissão sobre o dado.</summary>
    internal IReadOnlyList<string> ChavesOcultas { get; init; } = [];

    /// <summary>Nulo quando a banca não é a de pré-análise, que é a única que pede reenvio.</summary>
    internal PreAnaliseDoCadastro? PreAnalise { get; init; }

    private static SentidoDoMotivo Sentido(MotivoParaDecidirDto motivo) =>
        CatalogoDe<SentidoDoMotivo>.TentarObter(motivo.Sentido.Codigo, out SentidoDoMotivo sentido)
            ? sentido
            : throw new InvalidOperationException("O motivo lido não tem um sentido conhecido.");
}

/// <summary>Responde, a partir da banca, o que ela lê de um cadastro além do que a lista já mostra.</summary>
public sealed class ConteudoLidoPelaBanca(
    IMotivoDeDecisaoDoProcessoRepository motivos, ItensDeConferenciaDoCadastro itens, ItensDoCadastroAberto documentos)
{
    internal async Task<Result<ConteudoDoCadastro>> LerAsync(
        Guid avaliacaoId, CadastroNaVersao cadastro, LeitorDosCadastros leitor, CancellationToken cancellationToken)
    {
        Result<ItensAConferirLidos> aConferir = await itens.ListarAsync(avaliacaoId, cadastro, leitor, cancellationToken).ConfigureAwait(false);
        if (aConferir.IsFailure) return Result<ConteudoDoCadastro>.Failure(aConferir.Error!);
        Result<ItensDoCadastro> dosDocumentos = await documentos.ListarAsync(avaliacaoId, cadastro, leitor.Decisao, cancellationToken).ConfigureAwait(false);
        return dosDocumentos.IsFailure
            ? Result<ConteudoDoCadastro>.Failure(dosDocumentos.Error!)
            : Result<ConteudoDoCadastro>.Success(Montar(cadastro, aConferir.Value!, dosDocumentos.Value!,
                await MotivosAsync(cadastro, cancellationToken).ConfigureAwait(false)));
    }

    private static ConteudoDoCadastro Montar(CadastroNaVersao cadastro, ItensAConferirLidos aConferir,
        ItensDoCadastro dosDocumentos, IReadOnlyList<MotivoDeDecisaoDoProcesso> daVersao) =>
        new(ParaDecidir(cadastro.Banca, daVersao), aConferir.Itens, dosDocumentos)
        {
            EscolhaDaListaId = aConferir.EscolhaDaListaId,
            ChavesOcultas = aConferir.Ocultas,
            PreAnalise = DaPreAnalise(cadastro, daVersao),
            DadosDeclarados = SecoesDeclaradasDoCadastro.Montar(cadastro.Versao, dosDocumentos.Lido.DadosLidos),
            DadosCalculados = DadosCalculadosDoCadastro.Montar(cadastro.Versao, dosDocumentos.Lido.DadosLidos),
        };

    private async Task<IReadOnlyList<MotivoDeDecisaoDoProcesso>> MotivosAsync(CadastroNaVersao cadastro, CancellationToken cancellationToken) =>
        await motivos.ListarDaVersaoPublicadaAsync(
            cadastro.Encaminhamento.ProcessoSeletivoId, cadastro.Versao.NumeroDaVersao, cancellationToken).ConfigureAwait(false) ?? [];

    internal async Task<IReadOnlyList<MotivoParaDecidirDto>> MotivosParaDecidirAsync(CadastroNaVersao cadastro, CancellationToken cancellationToken) =>
        ParaDecidir(cadastro.Banca, await MotivosAsync(cadastro, cancellationToken).ConfigureAwait(false));

    /// <summary>
    /// Os motivos que o edital deu à etapa, só dos tipos de decisão que a banca avalia. O de falta de envio dos documentos não vai à banca:
    /// quem o aplica é o sistema.
    /// </summary>
    private static IReadOnlyList<MotivoParaDecidirDto> ParaDecidir(BancaDaEtapa banca, IReadOnlyList<MotivoDeDecisaoDoProcesso> daVersao) =>
        [.. daVersao.Where(motivo => motivo.Lugar.EtapaProcessoId == banca.EtapaProcessoId && banca.Tipo.AvaliaODecisao(motivo.Tipo)
                && !motivo.EhDaFaltaDeEnvio)
            .OrderBy(static motivo => motivo.Tipo).ThenBy(static motivo => motivo.Codigo.Valor, StringComparer.Ordinal)
            .Select(Oferecido)];

    private static PreAnaliseDoCadastro? DaPreAnalise(CadastroNaVersao cadastro, IReadOnlyList<MotivoDeDecisaoDoProcesso> daVersao)
    {
        if (cadastro.Banca.Tipo.Papel != PapelDaBanca.ConfereEPedeReenvio)
        {
            return null;
        }

        ConfiguracaoPublicada configuracao = cadastro.Versao.Configuracao;
        EtapaProcesso etapa = configuracao.Avaliacao.Etapas.Single(etapa => etapa.Id == cadastro.Banca.EtapaProcessoId);
        return new(cadastro.Banca, [.. MotivosDaPreAnalise.Oferecidos(daVersao, etapa.Chave.Valor,
            configuracao.Avaliacao.Etapas, configuracao.Cronograma.CronogramaFases).Select(Oferecido)]);
    }

    private static MotivoParaDecidirDto Oferecido(MotivoDeDecisaoDoProcesso motivo) =>
        new(motivo.MotivoDeDecisaoOrigemId, CodigoComRotulo<TipoMotivoDeDecisao>.De(motivo.Tipo),
            motivo.Codigo.Valor, motivo.Descricao, CodigoComRotulo<SentidoDoMotivo>.De(motivo.Sentido));
}
