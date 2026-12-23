namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os itens que a banca confere num cadastro e a escolha da lista de que saíram.</summary>
/// <param name="EscolhaDaListaId">A escolha feita pela unidade; nula quando os itens são os do edital ou não há lista.</param>
/// <param name="Itens">Os que valem para o cadastro e a pessoa vê, na ordem da lista.</param>
/// <param name="Ocultas">
/// As chaves dos itens do edital que ela não vê por falta de permissão sobre o dado: não se sabe se valem.
/// </param>
internal sealed record ItensAConferirLidos(Guid? EscolhaDaListaId, IReadOnlyList<ItemAConferirDto> Itens, IReadOnlyList<string> Ocultas);

/// <summary>
/// Os itens que a banca confere num cadastro: os da lista que a unidade escolheu para a análise ou, sem escolha, os do edital da chamada
/// que valem para a pessoa candidata e que quem consulta pode ver (UNI-REQ-0652). O item do edital vale quando a condição dele é
/// verdadeira, ainda que outra alternativa dela cite dado que a versão não coleta nem calcula.
/// </summary>
public sealed class ItensDeConferenciaDoCadastro(LeituraDosCadastros leitura, ApuracaoDosCadastros apuracao,
    AcessoAoConteudoDoCadastro acesso, IEscolhaDaListaDeConferenciaRepository escolhas)
{
    /// <summary>Os itens que valem agora. Quem chama já decidiu a consulta da avaliação e já conferiu quem pode abrir o cadastro.</summary>
    /// <returns>A falha da apuração: a lista sem os itens que dependem de resposta pareceria completa.</returns>
    internal async Task<Result<ItensAConferirLidos>> ListarAsync(
        Guid avaliacaoId, CadastroNaVersao cadastro, LeitorDosCadastros leitor, CancellationToken cancellationToken)
    {
        if (await EscolhaEmVigorAsync(cadastro, cancellationToken).ConfigureAwait(false) is { } escolha)
        {
            return Result<ItensAConferirLidos>.Success(new(escolha.Id, Copiados(escolha), Ocultas: []));
        }

        return await DoEditalAsync(avaliacaoId, cadastro, leitor, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>A lista que a unidade escolheu para a análise do cadastro; nula enquanto ela não escolheu.</summary>
    internal async Task<EscolhaDaListaDeConferencia?> EscolhaEmVigorAsync(CadastroNaVersao cadastro, CancellationToken cancellationToken) =>
        PrimeiraBancaDaAnalise(cadastro) is { } primeira
            ? await escolhas.ObterUltimaAsync(cadastro.Encaminhamento.ProcessoSeletivoId, primeira, cancellationToken).ConfigureAwait(false)
            : null;

    /// <summary>Os itens da lista que alguém leu ao marcar: os da escolha registrada ou, sem ela, os do edital.</summary>
    internal async Task<Result<IReadOnlyList<ItemAConferirDto>>> DaListaLidaAsync(Guid? escolhaDaListaId, Guid avaliacaoId,
        CadastroNaVersao cadastro, LeitorDosCadastros leitor, CancellationToken cancellationToken)
    {
        if (escolhaDaListaId is { } id)
        {
            return Result<IReadOnlyList<ItemAConferirDto>>.Success(
                Copiados((await escolhas.ObterPorIdAsync(id, cancellationToken).ConfigureAwait(false))!));
        }

        Result<ItensAConferirLidos> doEdital = await DoEditalAsync(avaliacaoId, cadastro, leitor, cancellationToken).ConfigureAwait(false);
        return doEdital.IsFailure
            ? Result<IReadOnlyList<ItemAConferirDto>>.Failure(doEdital.Error!)
            : Result<IReadOnlyList<ItemAConferirDto>>.Success(doEdital.Value!.Itens);
    }

    /// <summary>
    /// As chaves dos itens da lista atual que já estavam, com o mesmo texto, na lista lida ao marcar: só a resposta deles se conserva.
    /// </summary>
    internal async Task<Result<IReadOnlyList<string>>> ChavesQueContinuamAsync(
        Guid? escolhaLida, CadastroAbertoParaLer aberto, CancellationToken cancellationToken)
    {
        if (escolhaLida == aberto.Conteudo.EscolhaDaListaId)
        {
            return Result<IReadOnlyList<string>>.Success(aberto.Conteudo.ChavesDeConferencia());
        }

        Result<IReadOnlyList<ItemAConferirDto>> lidos = await DaListaLidaAsync(
            escolhaLida, aberto.Avaliacao.Id, aberto.NaVersao, aberto.Leitor, cancellationToken).ConfigureAwait(false);
        return lidos.IsFailure
            ? Result<IReadOnlyList<string>>.Failure(lidos.Error!)
            : Result<IReadOnlyList<string>>.Success([.. aberto.Conteudo.ItensDeConferencia.Where(item =>
                lidos.Value!.Any(lido => lido.Chave == item.Chave && lido.Texto == item.Texto)).Select(static item => item.Chave)]);
    }

    /// <summary>Cada resposta com o texto do item na lista lida; a de item que a lista não traz para quem consulta não sai.</summary>
    internal static IReadOnlyList<MarcacaoDoParecerDto> ComTexto(
        IReadOnlyList<MarcacaoConferida> marcacoes, IReadOnlyList<ItemAConferirDto> lidos) =>
        [.. marcacoes.Join(lidos, static marcacao => marcacao.Chave, static item => item.Chave,
            static (marcacao, item) => new MarcacaoDoParecerDto(marcacao.Chave, item.Texto, marcacao.Resposta.Codigo()))];

    // A análise é identificada pela primeira banca dela, e a que a unidade cadastrou está na mesma análise que a de origem.
    private static Guid? PrimeiraBancaDaAnalise(CadastroNaVersao cadastro) => cadastro.Versao.Configuracao.Cronograma.CronogramaFases
        .SelectMany(fase => AnaliseComBancas.Da(fase, cadastro.Versao.Configuracao))
        .FirstOrDefault(analise => analise.TemABanca(cadastro.Banca.Id))?.PrimeiraBancaId;

    private static IReadOnlyList<ItemAConferirDto> Copiados(EscolhaDaListaDeConferencia escolha) =>
        [.. escolha.Itens.Select(static item => new ItemAConferirDto(item.Chave.Valor, item.Texto))];

    private async Task<Result<ItensAConferirLidos>> DoEditalAsync(
        Guid avaliacaoId, CadastroNaVersao cadastro, LeitorDosCadastros leitor, CancellationToken cancellationToken)
    {
        ItemDeConferencia[] declarados = [.. (cadastro.Versao.Configuracao.Avaliacao.ConferenciasDasBancas.Buscar(cadastro.Banca.Chave)?.Itens ?? [])
            .OrderBy(static item => item.Posicao)];
        ItemDeConferencia[] comCondicao = await VisiveisAsync(
            cadastro, leitor, [.. declarados.Where(static item => item.Predicado is not null)], cancellationToken).ConfigureAwait(false);
        Result<IReadOnlySet<ChaveLocal>> queValem = await QueValemAsync(avaliacaoId, cadastro, comCondicao, cancellationToken).ConfigureAwait(false);
        return queValem.IsFailure
            ? Result<ItensAConferirLidos>.Failure(queValem.Error!)
            : Result<ItensAConferirLidos>.Success(Apurados(declarados, comCondicao, queValem.Value!));
    }

    private static ItensAConferirLidos Apurados(
        ItemDeConferencia[] declarados, ItemDeConferencia[] comCondicaoVisiveis, IReadOnlySet<ChaveLocal> queValem) => new(
            EscolhaDaListaId: null,
            [.. declarados.Where(item => item.Predicado is null || queValem.Contains(item.Chave))
                .Select(static item => new ItemAConferirDto(item.Chave.Valor, item.Texto))],
            [.. declarados.Where(item => item.Predicado is not null && !comCondicaoVisiveis.Contains(item)).Select(static item => item.Chave.Valor)]);

    private async Task<ItemDeConferencia[]> VisiveisAsync(
        CadastroNaVersao cadastro, LeitorDosCadastros leitor, ItemDeConferencia[] comCondicao, CancellationToken cancellationToken)
    {
        if (comCondicao.Length == 0) return [];
        Dictionary<string, ClassificacaoDeProtecao> classes = ClassesDosDados(cadastro.Versao, comCondicao);
        IPermissoesDaProjecao decisoes = await acesso.DecidirAsync(leitor.Decisao, [cadastro.Encaminhamento.InscricaoId],
            classes.Values.Select(static classe => (NaturezaDoItem.Dado, classe)), cancellationToken).ConfigureAwait(false);
        return [.. comCondicao.Where(item => DadosDaPessoa(item).All(dado => decisoes.Permite(NaturezaDoItem.Dado, classes[dado])))];
    }

    // A modalidade da convocação não entra: ela já está no próprio cadastro, para quem o abre.
    private static IEnumerable<string> DadosDaPessoa(ItemDeConferencia item) =>
        item.Predicado!.DadosCitados.Where(static dado => !string.Equals(dado, ModalidadeDoCandidato.DadoDaConvocacao, StringComparison.Ordinal));

    /// <summary>A classe que a versão congelou para cada dado citado; o que ela não classifica conta como sensível.</summary>
    private static Dictionary<string, ClassificacaoDeProtecao> ClassesDosDados(ConfiguracaoVigente versao, ItemDeConferencia[] comCondicao)
    {
        Dictionary<string, ClassificacaoDeProtecao> derivados = ProtecaoVigenteDasExigenciasDoProcesso.ClassificacaoDosDerivados(versao.DadosDerivados);
        return comCondicao.SelectMany(DadosDaPessoa).Distinct(StringComparer.Ordinal).ToDictionary(static dado => dado,
            dado => ClassificacoesDeProtecao.Resolvida(ProtecaoDasExigencias.NivelDoDado(versao.Configuracao.Coleta.Campos, derivados, dado)),
            StringComparer.Ordinal);
    }

    private async Task<Result<IReadOnlySet<ChaveLocal>>> QueValemAsync(
        Guid avaliacaoId, CadastroNaVersao cadastro, ItemDeConferencia[] comCondicao, CancellationToken cancellationToken)
    {
        if (comCondicao.Length == 0) return Result<IReadOnlySet<ChaveLocal>>.Success(new HashSet<ChaveLocal>());
        CadastroALer pedido = new(avaliacaoId, cadastro, ExigenciasDaBanca.Nenhuma);
        CadastroLido lido = (await leitura.LerSemDocumentosAsync([pedido], cancellationToken).ConfigureAwait(false))[0];
        // A inscrição que não está enviada não tem resposta que valha: nenhum item com condição vale para ela.
        if (lido.Inscricao.Situacao != SituacaoInscricao.Enviada) return Result<IReadOnlySet<ChaveLocal>>.Success(new HashSet<ChaveLocal>());

        string[] citados = [.. comCondicao.SelectMany(static item => item.Predicado!.DadosCitados).Distinct(StringComparer.Ordinal)];
        Result<IReadOnlyDictionary<string, DadoResolvido>> dados = await apuracao
            .ResolverDadosAsync(cadastro.Versao, citados, lido, cancellationToken).ConfigureAwait(false);
        return dados.IsFailure
            ? Result<IReadOnlySet<ChaveLocal>>.Failure(dados.Error!)
            : Result<IReadOnlySet<ChaveLocal>>.Success(QueSeCumprem(comCondicao, dados.Value!));
    }

    // A condição falsa e a que ainda não se pode determinar não valem.
    private static HashSet<ChaveLocal> QueSeCumprem(ItemDeConferencia[] comCondicao, IReadOnlyDictionary<string, DadoResolvido> dados) =>
        [.. comCondicao.Where(item => item.Predicado!.Avaliar(dados) == Ternario.Verdadeiro).Select(static item => item.Chave)];
}
