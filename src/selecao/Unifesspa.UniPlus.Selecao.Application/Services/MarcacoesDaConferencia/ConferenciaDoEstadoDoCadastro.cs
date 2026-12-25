namespace Unifesspa.UniPlus.Selecao.Application.Services.MarcacoesDaConferencia;

using AnaliseDosCadastros;

using Domain.Entities;
using Domain.Enums;
using Domain.Errors;
using Domain.Interfaces;
using Domain.ProcessosSeletivos;
using Domain.ValueObjects;

using Kernel.Results;

using Services.AcessoPelaBanca;
using Services.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Confere, com os bloqueios já tomados, se quem está com o cadastro pode salvar marcações dele, concluir ou reabrir a pré-análise. O parecer
/// vigente e o prazo de envio encerrado não impedem. A designação que mudou e o cadastro não encontrado saem sozinhos; as recusas pela situação saem juntas, e só
/// sem elas se confere a versão lida do cadastro.
/// </summary>
public sealed class ConferenciaDoEstadoDoCadastro(DesignacaoDeQuemAvaliaSobTrava quemAvalia, BuscaDoCadastroSobTrava busca,
    IAvaliacoesDaConvocacaoRepository avaliacoes, LeituraDaSituacaoDaBanca situacaoDaBanca)
{
    /// <param name="recusasDoAto">As recusas que dependem do ato; sem elas, valem as de quem marca e conclui.</param>
    internal async Task<Result<CadastroLiberado>> ConferirAsync(PedidoSobreOCadastro pedido, CadastroRelido relido,
        PessoaDaBanca pessoa, DateTimeOffset instante, CancellationToken cancellationToken,
        Func<CadastroLiberado, IEnumerable<DomainError?>>? recusasDoAto = null)
    {
        DesignacaoNaBanca? designacao = await quemAvalia
            .ConferirAsync(pedido.AtoAutorizado, pedido.ProcessoSeletivoId, pessoa, instante, cancellationToken).ConfigureAwait(false);
        if (designacao is null)
        {
            return Result<CadastroLiberado>.Failure(AtoAutorizadoDaBanca.DesignacaoMudou);
        }

        CadastroEncontrado? cadastro = await busca.EncontrarAsync(pedido.AtoAutorizado, pedido.ProcessoSeletivoId,
            pedido.AvaliacaoId, BancaEmQueSeAssumeCadastro.Buscar, cancellationToken).ConfigureAwait(false);
        return cadastro is null
            ? Result<CadastroLiberado>.Failure(AvaliacaoDaConvocacaoErrors.NaoEncontrada())
            : await ConferirCadastroAsync(pedido, relido, (cadastro, designacao), instante,
                recusasDoAto ?? (liberado => RecusasDeQuemMarca(liberado, relido)), cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<CadastroLiberado>> ConferirCadastroAsync(PedidoSobreOCadastro pedido, CadastroRelido relido,
        (CadastroEncontrado Cadastro, DesignacaoNaBanca Designacao) lido, DateTimeOffset instante,
        Func<CadastroLiberado, IEnumerable<DomainError?>> recusasDoAto, CancellationToken cancellationToken)
    {
        Result<SituacaoDaBancaNaChamada> situacao = await LerSituacaoAsync(
            pedido, relido, lido.Cadastro.Banca, instante, cancellationToken).ConfigureAwait(false);
        if (situacao.IsFailure)
        {
            return Result<CadastroLiberado>.Failure(situacao.Error!);
        }

        CadastroLiberado liberado = new(lido.Cadastro.Avaliacao, lido.Designacao);
        return Decidir(pedido, relido, liberado, Recusas(recusasDoAto(liberado), situacao.Value!));
    }

    // Só quem decide tem resultado publicado: a pré-análise não o produz.
    private Task<Result<SituacaoDaBancaNaChamada>> LerSituacaoAsync(PedidoSobreOCadastro pedido, CadastroRelido relido,
        BancaDaEtapa banca, DateTimeOffset instante, CancellationToken cancellationToken) =>
        banca.Tipo.Papel == PapelDaBanca.AvaliaOMerito
            ? situacaoDaBanca.LerAsync(pedido.AtoAutorizado, pedido.ProcessoSeletivoId, relido.Encaminhamento.ChamadaId, instante, cancellationToken)
            : situacaoDaBanca.LerSemResultadoAsync(pedido.AtoAutorizado, pedido.ProcessoSeletivoId, instante, cancellationToken);

    private static IReadOnlyList<DomainError> RecusasDeQuemMarca(CadastroLiberado cadastro, CadastroRelido relido) =>
        cadastro.Avaliacao.RecusasParaConcluirPreAnalise(
            cadastro.Designacao.Id, relido.Documentos is { EnviouNestaConvocacao: false });

    private static DomainError[] Recusas(IEnumerable<DomainError?> doAto, SituacaoDaBancaNaChamada situacao)
    {
        DomainError?[] recusas =
        [
            situacao.ConfiguracaoMudou,
            .. doAto,
            situacao.RecusaPeloResultado(),
        ];
        return [.. recusas.OfType<DomainError>()];
    }

    private Result<CadastroLiberado> Decidir(
        PedidoSobreOCadastro pedido, CadastroRelido relido, CadastroLiberado cadastro, DomainError[] recusas)
    {
        if (recusas.Length > 0)
        {
            return Result<CadastroLiberado>.ValidationFailure([.. recusas.Select(static recusa => new FieldError(null, recusa))]);
        }

        DomainError? desatualizada = RevisaoRelida.Recusa(
            relido.Documentos, pedido.Precondicao, avaliacoes.ObterVersaoDaLinha(cadastro.Avaliacao));
        return desatualizada is null
            ? Result<CadastroLiberado>.Success(cadastro)
            : Result<CadastroLiberado>.Failure(desatualizada);
    }
}
