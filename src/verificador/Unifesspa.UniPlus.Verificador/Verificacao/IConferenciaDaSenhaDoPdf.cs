namespace Unifesspa.UniPlus.Verificador.Verificacao;

public interface IConferenciaDaSenhaDoPdf
{
    /// <summary>Confere se o PDF exige senha para abrir. O protegido só contra edição ou impressão abre sem ela.</summary>
    /// <exception cref="InvalidOperationException">A conferência não pôde ser feita, por falha da instalação.</exception>
    Task<RespostaSobreASenha> ConferirAsync(FileStream pdf, CancellationToken cancellationToken);
}
