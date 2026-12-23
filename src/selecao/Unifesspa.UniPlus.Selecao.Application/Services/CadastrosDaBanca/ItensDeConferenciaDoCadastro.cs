namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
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
public sealed class ItensDeConferenciaDoCadastro(IInscricaoRepository inscricoes, ApuracaoPorVersaoDoFormulario apuracao,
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
        IReadOnlyList<ResumoDaInscricaoDoProcesso> resumos = await inscricoes.ObterResumosAsync(
            encaminhamento.ProcessoSeletivoId, [encaminhamento.InscricaoId], new(false, false), cancellationToken).ConfigureAwait(false);
        Result<Dictionary<Guid, Result<IReadOnlySet<ChaveLocal>>>> apurados = await apuracao.ApurarAsync(encaminhamento.ProcessoSeletivoId,
            cadastro.Versao.NumeroDaVersao, [.. resumos.Where(static resumo => resumo.Situacao == SituacaoInscricao.Enviada)],
            contexto => new ItensDeConferenciaNaVersaoFixada(contexto, comCondicao, encaminhamento.ModalidadeDeOrigemCodigo), cancellationToken).ConfigureAwait(false);
        return DaInscricao(apurados, encaminhamento.InscricaoId);
    }

    // A inscrição que não está entre as enviadas não tem resposta: nenhum item com condição vale para ela.
    private static Result<IReadOnlySet<ChaveLocal>> DaInscricao(Result<Dictionary<Guid, Result<IReadOnlySet<ChaveLocal>>>> apurados, Guid inscricaoId)
    {
        if (apurados.IsFailure)
        {
            return Result<IReadOnlySet<ChaveLocal>>.Failure(apurados.Error!);
        }

        return apurados.Value!.TryGetValue(inscricaoId, out Result<IReadOnlySet<ChaveLocal>>? daInscricao)
            ? daInscricao
            : Result<IReadOnlySet<ChaveLocal>>.Success(new HashSet<ChaveLocal>());
    }
}
