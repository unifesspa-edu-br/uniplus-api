namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Authorization.Projecao;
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
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os itens que a banca confere num cadastro: os do edital da chamada que valem para a pessoa candidata e que quem consulta pode ver
/// (UNI-REQ-0652). O item sobre dado sem permissão nem chega a ser avaliado, e a resposta não diz que ele existe.
/// </summary>
public sealed class ItensDeConferenciaDoCadastro(IInscricaoRepository inscricoes, ResolucaoDosDadosDasInscricoes resolucao,
    ProjetorDeItens projetor, IPortaDePermissaoPorPar porta)
{
    /// <summary>Os itens na ordem do edital. Quem chama já decidiu a consulta da avaliação e já conferiu quem pode abrir o cadastro.</summary>
    /// <returns>A falha da apuração: a lista sem os itens que dependem de resposta pareceria completa.</returns>
    internal async Task<Result<IReadOnlyList<ItemAConferirDto>>> ListarAsync(CadastroNaVersao cadastro, CancellationToken cancellationToken)
    {
        ItemDeConferencia[] declarados = [.. (cadastro.Versao.Configuracao.Avaliacao.ConferenciasDasBancas.Buscar(cadastro.Banca.Chave)?.Itens ?? [])
            .OrderBy(static item => item.Posicao)];
        ItemDeConferencia[] comCondicao = await VisiveisAsync(
            cadastro, [.. declarados.Where(static item => item.Predicado is not null)], cancellationToken).ConfigureAwait(false);
        Result<IReadOnlySet<ChaveLocal>> queValem = await QueValemAsync(cadastro, comCondicao, cancellationToken).ConfigureAwait(false);
        return queValem.IsFailure
            ? Result<IReadOnlyList<ItemAConferirDto>>.Failure(queValem.Error!)
            : Result<IReadOnlyList<ItemAConferirDto>>.Success([.. declarados.Where(item => item.Predicado is null || queValem.Value!.Contains(item.Chave))
                .Select(static item => new ItemAConferirDto(item.Chave.Valor, item.Texto))]);
    }

    private async Task<ItemDeConferencia[]> VisiveisAsync(CadastroNaVersao cadastro, ItemDeConferencia[] comCondicao, CancellationToken cancellationToken)
    {
        Dictionary<string, ClassificacaoDeProtecao?> classes = ClassesDosDados(cadastro.Versao, comCondicao);
        DecisoesDaProjecao decisoes = await projetor.DecidirAsync(porta, cadastro.Recurso,
            classes.Values.OfType<ClassificacaoDeProtecao>().Select(static classe => (NaturezaDoItem.Dado, classe)), cancellationToken).ConfigureAwait(false);
        await projetor.RegistrarAsync(decisoes, cancellationToken).ConfigureAwait(false);
        return [.. comCondicao.Where(item => DadosDaPessoa(item).All(dado =>
            classes[dado] is { } classe && decisoes.Permite(NaturezaDoItem.Dado, classe)))];
    }

    // A modalidade da convocação não entra: ela já está no próprio cadastro, para quem o abre.
    private static IEnumerable<string> DadosDaPessoa(ItemDeConferencia item) =>
        item.Predicado!.DadosCitados.Where(static dado => !string.Equals(dado, ModalidadeDoCandidato.DadoDaConvocacao, StringComparison.Ordinal));

    /// <summary>A classe que a versão congelou para cada dado citado; nula quando ela não a declara, e então o item não aparece.</summary>
    private static Dictionary<string, ClassificacaoDeProtecao?> ClassesDosDados(ConfiguracaoVigente versao, ItemDeConferencia[] comCondicao)
    {
        Dictionary<string, ClassificacaoDeProtecao> derivados = ProtecaoVigenteDasExigenciasDoProcesso.ClassificacaoDosDerivados(versao.DadosDerivados);
        return comCondicao.SelectMany(DadosDaPessoa).Distinct(StringComparer.Ordinal).ToDictionary(static dado => dado,
            dado => ProtecaoDasExigencias.NivelDoDado(versao.Configuracao.Coleta.Campos, derivados, dado), StringComparer.Ordinal);
    }

    private async Task<Result<IReadOnlySet<ChaveLocal>>> QueValemAsync(CadastroNaVersao cadastro, ItemDeConferencia[] comCondicao, CancellationToken cancellationToken)
    {
        if (comCondicao.Length == 0)
        {
            return Result<IReadOnlySet<ChaveLocal>>.Success(new HashSet<ChaveLocal>());
        }

        EncaminhamentoDaConvocacao encaminhamento = cadastro.Encaminhamento;
        Result<Dictionary<Guid, Result<DadosResolvidosDaInscricao>>> resolvidos = await resolucao
            .ResolverAsync(await PedidoAsync(cadastro, comCondicao, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
        return resolvidos.IsFailure
            ? Result<IReadOnlySet<ChaveLocal>>.Failure(resolvidos.Error!)
            : DaInscricao(resolvidos.Value!, encaminhamento.InscricaoId, comCondicao);
    }

    private async Task<PedidoDeDadosDasInscricoes> PedidoAsync(CadastroNaVersao cadastro, ItemDeConferencia[] comCondicao, CancellationToken cancellationToken)
    {
        EncaminhamentoDaConvocacao encaminhamento = cadastro.Encaminhamento;
        IReadOnlyList<ResumoDaInscricaoDoProcesso> resumos = await inscricoes.ObterResumosAsync(
            encaminhamento.ProcessoSeletivoId, [encaminhamento.InscricaoId], new(false, false), cancellationToken).ConfigureAwait(false);
        string[] citados = [.. comCondicao.SelectMany(static item => item.Predicado!.DadosCitados).Distinct(StringComparer.Ordinal)];
        return new(encaminhamento.ProcessoSeletivoId, cadastro.Versao.NumeroDaVersao, citados,
            [.. resumos.Where(static resumo => resumo.Situacao == SituacaoInscricao.Enviada).Select(InscricaoNaVersaoFixada.De)])
        {
            Informados = ModalidadeDoCandidato.SoAModalidade(encaminhamento.ModalidadeDeOrigemCodigo),
        };
    }

    // A inscrição que não está entre as enviadas não tem resposta: nenhum item com condição vale para ela.
    private static Result<IReadOnlySet<ChaveLocal>> DaInscricao(
        Dictionary<Guid, Result<DadosResolvidosDaInscricao>> resolvidos, Guid inscricaoId, ItemDeConferencia[] comCondicao)
    {
        if (!resolvidos.TryGetValue(inscricaoId, out Result<DadosResolvidosDaInscricao>? daInscricao))
        {
            return Result<IReadOnlySet<ChaveLocal>>.Success(new HashSet<ChaveLocal>());
        }

        return daInscricao.IsFailure
            ? Result<IReadOnlySet<ChaveLocal>>.Failure(daInscricao.Error!)
            : Result<IReadOnlySet<ChaveLocal>>.Success(QueSeCumprem(comCondicao, daInscricao.Value!.Dados));
    }

    // A condição falsa e a que ainda não se pode determinar não valem.
    private static HashSet<ChaveLocal> QueSeCumprem(ItemDeConferencia[] comCondicao, IReadOnlyDictionary<string, DadoResolvido> dados) =>
        [.. comCondicao.Where(item => item.Predicado!.Avaliar(dados) == Ternario.Verdadeiro).Select(static item => item.Chave)];
}
