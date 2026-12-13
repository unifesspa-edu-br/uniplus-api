namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.Retificacao;

using System.Text.Json;

using Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Publicacao;
using Domain.ProcessosSeletivos.Retificacao;

using Kernel.Results;

using Services;
using Services.DocumentoDaConfiguracao;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;

public sealed class AnaliseDaRetificacao(
    IProcessoSeletivoRepository processos, IVerificadorDeAcesso verificador, IUnitOfWork unitOfWork,
    LeituraDoPedidoDaRetificacao leitura, LeituraDaBaseDaRetificacao bases, ConferenciaDaAnaliseDaRetificacao conferencia)
{
    public async Task<Result<AnaliseDaRetificacaoDto>> AnalisarAsync(AnalisarRetificacaoQuery query, CancellationToken cancellationToken)
    {
        try
        {
            ArgumentNullException.ThrowIfNull(query);
            return await AnalisarOPedidoAsync(query, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
        }
    }

    private async Task<Result<AnaliseDaRetificacaoDto>> AnalisarOPedidoAsync(AnalisarRetificacaoQuery query, CancellationToken ct)
    {
        Result<DocumentoLido> documento = leitura.LerODocumento(query.Configuracao.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? null : query.Configuracao.GetRawText());
        Result<CiclosNovosDeclarados> ciclos = CiclosNovosDoPedido.Ler(query.CiclosNovos);
        if (documento.IsFailure || ciclos.IsFailure)
        {
            return Resposta([], [.. documento.Errors, .. ciclos.Errors]);
        }
        return await CarregarProcessoAsync(query, documento.Value!, ciclos.Value!, ct).ConfigureAwait(false);
    }

    private async Task<Result<AnaliseDaRetificacaoDto>> CarregarProcessoAsync(
        AnalisarRetificacaoQuery query, DocumentoLido documento, CiclosNovosDeclarados ciclos, CancellationToken ct)
    {
        ProcessoSeletivo? processo = await processos.ObterComConfiguracaoAsync(query.ProcessoId, ct).ConfigureAwait(false);
        if (processo is null)
        {
            return Result<AnaliseDaRetificacaoDto>.Failure(AcessoAoProcesso.NaoEncontrado());
        }
        Result acesso = await AcessoAoProcesso.ExigirConfigurarNaUnidadeAtualAsync(verificador, processo.UnidadeAdministradoraOrigemId, processo.Id, ct).ConfigureAwait(false);
        if (acesso.IsFailure)
        {
            return Result<AnaliseDaRetificacaoDto>.ValidationFailure(acesso.Errors);
        }
        return await AnalisarOProcessoAsync(query, processo, documento, ciclos, ct).ConfigureAwait(false);
    }

    private async Task<Result<AnaliseDaRetificacaoDto>> AnalisarOProcessoAsync(
        AnalisarRetificacaoQuery query, ProcessoSeletivo processo, DocumentoLido documento, CiclosNovosDeclarados ciclos, CancellationToken ct)
    {
        Result<BaseDaRetificacao> lida = await bases.DaVersaoPublicadaAsync(processo, null, query.Precondicao, ct).ConfigureAwait(false);
        if (lida.IsFailure)
        {
            return Result<AnaliseDaRetificacaoDto>.ValidationFailure(lida.Errors);
        }
        Result transicao = ConferirTransicao(processo, query.Precondicao, lida.Value!);
        if (transicao.IsFailure)
        {
            return Result<AnaliseDaRetificacaoDto>.ValidationFailure(transicao.Errors);
        }
        return await conferencia.ConferirAsync(query, processo, documento, ciclos, lida.Value!, ct).ConfigureAwait(false);
    }

    private static Result ConferirTransicao(ProcessoSeletivo processo, Domain.ValueObjects.PrecondicaoIfMatch precondicao, BaseDaRetificacao baseDaRetificacao)
    {
        Result situacao = TransicoesDaVersao.ConferirSituacaoParaRetificar(processo.Situacao);
        return situacao.IsFailure ? situacao : TransicoesDaVersao.ConferirPrecondicaoDaRetificacao(precondicao, baseDaRetificacao.VersaoVigente);
    }

    internal static Result<AnaliseDaRetificacaoDto> Resposta(IReadOnlyList<ParteAlterada> partes, IReadOnlyList<FieldError> erros) =>
        Result<AnaliseDaRetificacaoDto>.Success(new(partes, erros));
}
