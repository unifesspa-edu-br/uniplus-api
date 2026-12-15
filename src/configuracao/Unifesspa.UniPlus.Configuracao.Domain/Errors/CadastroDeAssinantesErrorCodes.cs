namespace Unifesspa.UniPlus.Configuracao.Domain.Errors;

/// <summary>
/// Códigos de erro de domínio do cadastro de pessoas que podem assinar documentos (ADR-0193), prefixados por
/// <c>CadastroDeAssinantes.</c>. Nenhuma mensagem repete nome, CPF, e-mail, telefone ou conta da pessoa.
/// </summary>
public static class CadastroDeAssinantesErrorCodes
{
    public const string NomeObrigatorio = "CadastroDeAssinantes.NomeObrigatorio";
    public const string NomeTamanho = "CadastroDeAssinantes.NomeTamanho";
    public const string UnidadeObrigatoria = "CadastroDeAssinantes.UnidadeObrigatoria";
    public const string UnidadeDeDestinoIgualAtual = "CadastroDeAssinantes.UnidadeDeDestinoIgualAtual";
    public const string PessoaJaAtiva = "CadastroDeAssinantes.PessoaJaAtiva";
    public const string PessoaJaInativa = "CadastroDeAssinantes.PessoaJaInativa";
    public const string RemocaoDeQuemJaAceitou = "CadastroDeAssinantes.RemocaoDeQuemJaAceitou";
    public const string AceiteDePessoaInativa = "CadastroDeAssinantes.AceiteDePessoaInativa";
    public const string AceiteSemPendencia = "CadastroDeAssinantes.AceiteSemPendencia";
    public const string ContaDoAceiteInvalida = "CadastroDeAssinantes.ContaDoAceiteInvalida";
    public const string ContaDiferenteDaVinculada = "CadastroDeAssinantes.ContaDiferenteDaVinculada";
    public const string RevisaoDoAceiteDivergente = "CadastroDeAssinantes.RevisaoDoAceiteDivergente";
    public const string NaoEncontrado = "CadastroDeAssinantes.NaoEncontrado";
    public const string CpfJaCadastrado = "CadastroDeAssinantes.CpfJaCadastrado";
    public const string UnidadeNaoAtiva = "CadastroDeAssinantes.UnidadeNaoAtiva";
    public const string ConviteSemPendencia = "CadastroDeAssinantes.ConviteSemPendencia";
    public const string PrecondicaoRequerida = "CadastroDeAssinantes.PrecondicaoRequerida";
    public const string PrecondicaoFalhou = "CadastroDeAssinantes.PrecondicaoFalhou";
    public const string PrecondicaoMalformada = "CadastroDeAssinantes.PrecondicaoMalformada";
    public const string CampoNaoAceitaNulo = "CadastroDeAssinantes.CampoNaoAceitaNulo";
    public const string ConviteIndisponivel = "CadastroDeAssinantes.ConviteIndisponivel";
    public const string ConflitoDeConcorrencia = "CadastroDeAssinantes.ConflitoDeConcorrencia";
}
