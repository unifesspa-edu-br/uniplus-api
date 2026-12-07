namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.ArquivosEnviados;

/// <summary>
/// Arquivos do administrador para publicação, cuja confirmação é feita pelo servidor.
/// </summary>
public interface IArquivoDoAdministradorRepository : IArquivoConfirmadoPeloServidorRepository, IArquivosDoProcessoRepository
{
}
