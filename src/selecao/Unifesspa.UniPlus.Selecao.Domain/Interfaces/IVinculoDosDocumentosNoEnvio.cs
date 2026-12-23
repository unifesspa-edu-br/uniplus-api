namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Liga ao envio aceito de um formulário de convocação os documentos que passam a pertencer a ele, sem confirmar a transação.</summary>
public interface IVinculoDosDocumentosNoEnvio
{
    /// <summary>
    /// Aplica a correção pendente ou, no primeiro envio, cria uma com os arquivos que ainda não foram verificados, e passa ao
    /// preenchimento enviado os documentos que nenhum envio anterior aceitou ou que este alterou.
    /// </summary>
    Task VincularAsync(DocumentosDoEnvio envio, CancellationToken cancellationToken);
}
