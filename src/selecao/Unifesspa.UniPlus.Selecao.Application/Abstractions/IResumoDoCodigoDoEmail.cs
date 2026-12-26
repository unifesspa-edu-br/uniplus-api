namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>O resumo com chave do código enviado, para conferir o digitado sem guardar o código.</summary>
public interface IResumoDoCodigoDoEmail
{
    Task<byte[]> ResumirAsync(Guid confirmacaoId, string codigo, CancellationToken cancellationToken = default);
}
