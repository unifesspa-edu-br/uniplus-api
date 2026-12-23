namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;

public static class AtribuirCadastrosCommandHandler
{
    public static async Task<Result<CadastrosAtribuidosDto>> Handle(AtribuirCadastrosCommand command, PreparoDaAtribuicao preparo,
        TravasDoCadastro travas, AtribuicaoAPessoaEscolhida atribuicao, AutoriaDoAto autoria, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(preparo);
        ArgumentNullException.ThrowIfNull(travas);
        ArgumentNullException.ThrowIfNull(atribuicao);
        ArgumentNullException.ThrowIfNull(autoria);
        AtribuicaoPreparada preparada = await preparo.PrepararAsync(command, cancellationToken).ConfigureAwait(false);
        await travas.TomarAsync(command, preparada.Pedido.AvaliacaoIds, cancellationToken).ConfigureAwait(false);
        return await atribuicao.AtribuirAsync(command, preparada, autoria.Autora(), autoria.Agora(), cancellationToken).ConfigureAwait(false);
    }
}
