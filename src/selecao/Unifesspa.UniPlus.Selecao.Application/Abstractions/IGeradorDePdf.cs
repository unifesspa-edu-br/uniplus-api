namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Gera o PDF acessível de um documento feito de títulos e tabelas.</summary>
public interface IGeradorDePdf
{
    /// <summary>Converte o documento, sempre em português do Brasil, e devolve os bytes do PDF.</summary>
    /// <exception cref="FalhaNaGeracaoDoPdfException">O PDF não pôde ser gerado; o motivo ajuda a decidir se vale tentar de novo.</exception>
    /// <exception cref="OperationCanceledException">Quem chamou cancelou a operação.</exception>
    Task<byte[]> GerarAsync(DocumentoComTabelas documento, CancellationToken cancellationToken);
}
