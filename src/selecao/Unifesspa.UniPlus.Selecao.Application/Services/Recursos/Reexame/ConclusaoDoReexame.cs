namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos.Reexame;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Com os bloqueios tomados, confere a designação, a configuração e o que já foi concluído, e grava. A recusa do conteúdo do pedido
/// só é respondida depois das recusas pelo estado.
/// </summary>
public sealed class ConclusaoDoReexame(IReexamesDosRecursos reexames, ConferenciaDoEstadoParaOReexame estado, TravasDoCadastro travas,
    IAvaliacoesDaConvocacaoRepository avaliacoes, AutoriaDoAto autoria, IUnitOfWork unidade)
{
    private const string DocumentoJaConcluido = "ux_reexames_de_documento_versao_documento";

    internal async Task<Result<ReexameConcluidoDto>> ConcluirAsync(ConcluirReexameDoRecursoCommand command, ReexameLido lido,
        Result<IReadOnlyList<ConclusaoPreparada>> preparado, CancellationToken cancellationToken)
    {
        PessoaDaBanca pessoa = autoria.Autora();
        await TravarAsync(command, lido, pessoa, cancellationToken).ConfigureAwait(false);
        DateTimeOffset instante = autoria.Agora();
        Result<DesignacaoNaBanca> liberado = await estado
            .ConferirAsync(command, pessoa, lido, instante, cancellationToken).ConfigureAwait(false);
        if (liberado.IsFailure)
        {
            return Result<ReexameConcluidoDto>.Failure(liberado.Error!);
        }

        return preparado.IsFailure
            ? Result<ReexameConcluidoDto>.ValidationFailure(preparado.Errors)
            : await GravarAsync(command, lido, Concluidos(preparado.Value!, liberado.Value!.Id, pessoa, instante), cancellationToken)
                .ConfigureAwait(false);
    }

    // O cadastro travado faz duas conclusões do mesmo recurso acontecerem uma depois da outra.
    private async Task TravarAsync(
        ConcluirReexameDoRecursoCommand command, ReexameLido lido, PessoaDaBanca pessoa, CancellationToken cancellationToken)
    {
        Guid bancaId = command.AtoAutorizado.Vinculos.BancaId;
        await travas.TomarDaPessoaAsync(command.ProcessoSeletivoId, bancaId, pessoa, cancellationToken).ConfigureAwait(false);
        await avaliacoes.TravarAsync(lido.Reexame.Cadastro.Avaliacao.Id, bancaId, cancellationToken).ConfigureAwait(false);
    }

    private static IReadOnlyList<ReexameDeDocumento> Concluidos(
        IReadOnlyList<ConclusaoPreparada> preparadas, Guid designacaoId, PessoaDaBanca pessoa, DateTimeOffset instante) =>
        [.. preparadas.Select(preparada => ReexameDeDocumento.Concluir(
            preparada.Documento, designacaoId, pessoa, preparada.Id, preparada.Conteudo, instante))];

    // A rota tem chave de idempotência: o conflito vira recusa aqui, e o que não se salvou é descartado para a gravação
    // automática não o repetir (ADR-0119).
    private async Task<Result<ReexameConcluidoDto>> GravarAsync(ConcluirReexameDoRecursoCommand command, ReexameLido lido,
        IReadOnlyList<ReexameDeDocumento> conclusoes, CancellationToken cancellationToken)
    {
        reexames.Adicionar(conclusoes);
        try
        {
            await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception excecao) when (ConstraintVioladaNaGravacao.NomeDaConstraintDeUnicidadeViolada(excecao) == DocumentoJaConcluido)
        {
            unidade.DescartarAlteracoesNaoSalvas();
            return Result<ReexameConcluidoDto>.Failure(ReexameDoRecursoErrors.JaConcluido());
        }

        int aguardando = lido.Documentos.Count(static documento => documento.Situacao == SituacaoDoDocumentoNoReexame.AguardandoVerificacao);
        return Result<ReexameConcluidoDto>.Success(new(command.RecursoId, conclusoes[0].ConcluidoEm, aguardando));
    }
}
