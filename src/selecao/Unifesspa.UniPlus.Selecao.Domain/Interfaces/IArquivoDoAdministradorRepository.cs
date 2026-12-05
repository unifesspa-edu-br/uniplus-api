namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.ArquivosEnviados;

/// <summary>
/// Os arquivos do administrador (documento a publicar e modelo de documento), cuja confirmação lê o conteúdo e
/// grava a cópia. O arquivo do candidato não passa por aqui.
/// </summary>
public interface IArquivoDoAdministradorRepository : IArquivoConfirmadoPeloServidorRepository
{
    /// <summary>
    /// Marca para remoção, na gravação da unidade de trabalho, todos os arquivos da identidade do processo e devolve
    /// as chaves de objeto no armazenamento: a de envio e a da cópia gravada na confirmação de cada um, pendente ou confirmado
    /// (a cópia pode existir num pendente cuja confirmação falhou depois de gravá-la). Só identificadores; o nome do
    /// arquivo nunca entra na chave. Quem chama já bloqueia o dono, de modo que nenhuma confirmação corre junto.
    /// </summary>
    Task<IReadOnlyList<string>> RemoverDoProcessoAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default);
}
