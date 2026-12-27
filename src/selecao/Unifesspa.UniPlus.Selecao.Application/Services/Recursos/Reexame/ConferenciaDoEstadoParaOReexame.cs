namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos.Reexame;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere, com os bloqueios já tomados, se a pessoa ainda pode concluir os documentos que preparou.</summary>
public sealed class ConferenciaDoEstadoParaOReexame(
    DesignacaoDeQuemAvaliaSobTrava quemAvalia, ConfiguracaoVigenteDoProcesso configuracoes, IReexamesDosRecursos reexames,
    ConferenciaDaInscricaoDoCadastro inscricao, ICadastroDaBancaRepository cadastros)
{
    internal async Task<Result<DesignacaoNaBanca>> ConferirAsync(ConcluirReexameDoRecursoCommand command, PessoaDaBanca pessoa,
        ReexameLido lido, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        DesignacaoNaBanca? designacao = await quemAvalia
            .ConferirAsync(command.AtoAutorizado, command.ProcessoSeletivoId, pessoa, instante, cancellationToken).ConfigureAwait(false);
        if (designacao is null)
        {
            return Result<DesignacaoNaBanca>.Failure(AtoAutorizadoDaBanca.DesignacaoMudou);
        }

        DomainError? recusa = await RecusaDaBancaEncerrada.LerAsync(
                cadastros, command.ProcessoSeletivoId, command.AtoAutorizado.Vinculos.BancaId, cancellationToken).ConfigureAwait(false)
            ?? await RecusaDaConfiguracaoAsync(command, instante, cancellationToken).ConfigureAwait(false)
            ?? await inscricao.RecusaDaCanceladaAsync(lido.Reexame.Cadastro.Encaminhamento.InscricaoId, cancellationToken).ConfigureAwait(false)
            ?? await RecusaDoJaConcluidoAsync(command, lido, cancellationToken).ConfigureAwait(false);

        return recusa is null ? Result<DesignacaoNaBanca>.Success(designacao) : Result<DesignacaoNaBanca>.Failure(recusa);
    }

    private async Task<DomainError?> RecusaDaConfiguracaoAsync(
        ConcluirReexameDoRecursoCommand command, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await configuracoes
            .LerAsync(command.ProcessoSeletivoId, instante, cancellationToken).ConfigureAwait(false);

        return vigente.IsFailure ? vigente.Error : command.AtoAutorizado.RecusaPorConfiguracaoAlterada(vigente.Value!.VersaoConfiguracaoId);
    }

    // Vale também para o pedido com conteúdo recusado: o que estava por concluir na leitura e já não está foi concluído por outrem.
    private async Task<DomainError?> RecusaDoJaConcluidoAsync(
        ConcluirReexameDoRecursoCommand command, ReexameLido lido, CancellationToken cancellationToken)
    {
        DocumentoReenviadoNoRecurso[] pendentes = [.. lido.Documentos
            .Where(static documento => documento.Situacao == SituacaoDoDocumentoNoReexame.Pendente)
            .Select(static documento => documento.Documento)];
        if (pendentes.Length == 0)
        {
            return null;
        }

        IReadOnlyList<ReexameDeDocumento> conclusoes = await reexames.ListarConclusoesAsync(
            pendentes[0].VersaoDoRecursoId, command.AtoAutorizado.Vinculos.BancaId, cancellationToken).ConfigureAwait(false);

        return pendentes.Any(pendente => conclusoes.Any(conclusao => pendente.EDoDocumento(conclusao.ExigenciaId, conclusao.OcorrenciaId)))
            ? ReexameDoRecursoErrors.JaConcluido()
            : null;
    }
}
