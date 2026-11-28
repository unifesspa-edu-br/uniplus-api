namespace Unifesspa.UniPlus.Publicacoes.Application.Commands.TiposAtoPublicado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Domain.Entities;
using Unifesspa.UniPlus.Publicacoes.Domain.Interfaces;

/// <summary>
/// Consulta o cadastro para saber se a vigência intercepta outra versão viva do mesmo código. Serve à
/// criação e à atualização: a recusa é a mesma, e nasce no domínio.
/// </summary>
internal static class ConferenciaDaSobreposicaoDoTipoAtoPublicado
{
    /// <param name="excluirId">A própria versão, na atualização, para que ela não colida consigo mesma.</param>
    internal static async Task<FieldError?> ConferirAsync(
        ITipoAtoPublicadoRepository repository, string codigo, (DateOnly Inicio, DateOnly? Fim) janela,
        Guid? excluirId, CancellationToken cancellationToken)
    {
        bool sobreposta = await repository.ExisteSobreposicaoDeVigenciaAsync(
            codigo, janela.Inicio, janela.Fim, excluirId, cancellationToken).ConfigureAwait(false);
        return sobreposta ? TipoAtoPublicado.RecusaDeVigenciaSobreposta() : null;
    }
}
