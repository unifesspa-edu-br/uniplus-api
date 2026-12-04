namespace Unifesspa.UniPlus.Configuracao.Domain.Errors;

/// <summary>
/// Códigos de erro de domínio da <see cref="Entities.TipoFase"/> (UNI-REQ-0139),
/// prefixados por <c>TipoFase.</c>. Mapeados para status HTTP em
/// <c>ConfiguracaoDomainErrorRegistration</c>:
/// <list type="bullet">
///   <item><description><see cref="CodigoJaExiste"/> → 409 Conflict</description></item>
///   <item><description><see cref="RemocaoBloqueadaPorProcessoSeletivo"/> → 409 Conflict</description></item>
///   <item><description><see cref="NaoEncontrado"/> → 404 Not Found</description></item>
///   <item><description>demais → 422 Unprocessable Entity</description></item>
/// </list>
/// </summary>
public static class TipoFaseErrorCodes
{
    public const string CodigoObrigatorio = "TipoFase.CodigoObrigatorio";
    public const string CodigoFormatoInvalido = "TipoFase.CodigoFormatoInvalido";
    public const string CodigoForaDoConjuntoCanonico = "TipoFase.CodigoForaDoConjuntoCanonico";
    public const string CodigoJaExiste = "TipoFase.CodigoJaExiste";
    public const string NomeObrigatorio = "TipoFase.NomeObrigatorio";
    public const string NomeTamanho = "TipoFase.NomeTamanho";
    public const string DescricaoTamanho = "TipoFase.DescricaoTamanho";
    public const string AgrupaEtapasApenasAvaliacao = "TipoFase.AgrupaEtapasApenasAvaliacao";
    public const string SolicitacaoIsencaoApenasNaFaseDeIsencao = "TipoFase.SolicitacaoIsencaoApenasNaFaseDeIsencao";
    public const string ColetaInscricaoEIsencaoMutuamenteExclusivas = "TipoFase.ColetaInscricaoEIsencaoMutuamenteExclusivas";
    public const string BaseLegalTamanho = "TipoFase.BaseLegalTamanho";
    public const string RemocaoBloqueadaPorProcessoSeletivo = "TipoFase.RemocaoBloqueadaPorProcessoSeletivo";
    public const string NaoEncontrado = "TipoFase.NaoEncontrado";
    public const string OrigemDataObrigatoria = "TipoFase.OrigemDataObrigatoria";
    public const string OrigemDataInvalida = "TipoFase.OrigemDataInvalida";
    public const string UnidadeSugeridaNaoEncontrada = "TipoFase.UnidadeSugeridaNaoEncontrada";
}
