namespace Unifesspa.UniPlus.Selecao.Infrastructure.ApiAcademica;

/// <summary>O Uni+ não obteve do Keycloak o token para consultar a API acadêmica.</summary>
public sealed class ApiAcademicaAutenticacaoException : Exception
{
    public ApiAcademicaAutenticacaoException(string message) : base(message) { }

    public ApiAcademicaAutenticacaoException(string message, Exception innerException) : base(message, innerException) { }

    public ApiAcademicaAutenticacaoException() { }
}
