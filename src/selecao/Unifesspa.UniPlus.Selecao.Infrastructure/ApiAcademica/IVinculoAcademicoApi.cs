namespace Unifesspa.UniPlus.Selecao.Infrastructure.ApiAcademica;

using Refit;

/// <summary>A operação da API acadêmica que diz quem tem vínculo ativo de graduação.</summary>
internal interface IVinculoAcademicoApi
{
    /// <summary>
    /// Devolve a resposta como chegou, sem ler o corpo: em caso de recusa, o Refit leria e guardaria o corpo na exceção,
    /// junto da requisição com os CPFs.
    /// </summary>
    [Headers("Accept: application/vnd.unifesspa.academico.discentes.v1+json")]
    [Post("/api/academico/discentes/vinculo-ativo-de-graduacao/consulta")]
    Task<HttpResponseMessage> ConsultarAsync([Body] ConsultaDeVinculoRequest pedido, CancellationToken cancellationToken);
}
