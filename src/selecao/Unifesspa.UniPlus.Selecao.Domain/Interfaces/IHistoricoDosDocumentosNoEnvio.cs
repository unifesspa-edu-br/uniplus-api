namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Grava no histórico o que um envio mudou nos documentos da inscrição (ADR-0141), na transação de quem chama.</summary>
public interface IHistoricoDosDocumentosNoEnvio
{
    /// <summary>
    /// Deve ser chamado depois que o envio aplicou as mudanças nos arquivos e antes de o comprovante dele ser acrescentado: a
    /// comparação é com as mudanças ainda não gravadas e com os comprovantes anteriores.
    /// </summary>
    /// <param name="enviados">Os documentos que constam do comprovante deste envio.</param>
    Task RegistrarAsync(AutoriaDoEnvio autoria, IReadOnlyList<DocumentoDoComprovante> enviados, CancellationToken cancellationToken);
}
