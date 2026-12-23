namespace Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;

using Domain.Entities;

using Kernel.Results;

/// <summary>O que o candidato pode fazer, num momento, com os arquivos dos documentos que o edital exige.</summary>
public interface IPermissaoParaAlterarArquivos
{
    /// <summary>Se a exigência é de uma fase e de um grupo em que, neste preenchimento, se envia arquivo.</summary>
    bool RecebeArquivoNaFase(DocumentoExigido documento, string? grupoRepetido, FaseCronograma fase, ContextoDaVersaoFixada contexto);

    /// <summary>Por que não se altera arquivo do formulário agora; nulo quando se pode alterar.</summary>
    DomainError? RecusaDaAlteracao(string formulario);

    DomainError? RecusaDaOcorrencia(string formulario, string? grupoRepetido, string? ocorrenciaId);

    /// <summary>A recusa que vem só do prazo de envio do formulário; nulo dentro do prazo.</summary>
    DomainError? RecusaDoPrazo(string formulario);
}
