namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A passagem do arquivo pendente à verificação, a mesma para o documento da inscrição e para o do recurso.</summary>
internal static class ConfirmacaoDoArquivoPendente
{
    internal static DomainError? Recusa(ArquivoDaApresentacao arquivo, string etag, DateTimeOffset agora)
    {
        Result etagValido = ArquivoDaApresentacao.ValidarETag(etag);
        if (etagValido.IsFailure)
        {
            return etagValido.Error;
        }

        if (arquivo.Situacao != SituacaoDoArquivoDoCandidato.Pendente)
        {
            return ArquivoDaApresentacao.StatusInvalidoParaConfirmacao;
        }

        return arquivo.ExpiraEm + RemocaoDeEnviosPendentesVencidos.Tolerancia <= agora ? ArquivoDaApresentacao.ObjetoNaoEncontrado : null;
    }

    /// <summary>Confirma o arquivo já reivindicado nesta transação.</summary>
    internal static Result<ArquivoDaApresentacao> ConfirmarReivindicado(
        IDocumentoDaInscricaoRepository documentos, ArquivoDaApresentacao arquivo, string etag, TimeProvider relogio, PoliticaDeRepublicacao politica)
    {
        Result confirmacao = arquivo.Confirmar(etag, relogio, politica);
        if (confirmacao.IsFailure)
        {
            throw new InvalidOperationException(
                $"A confirmação do arquivo {arquivo.Id} falhou após a reivindicação atômica ({confirmacao.Error!.Code}); revertendo a transação.");
        }

        documentos.Atualizar(arquivo);
        return Result<ArquivoDaApresentacao>.Success(arquivo);
    }
}
