namespace Unifesspa.UniPlus.Selecao.Application.Queries.FormasDeEncaminhamento;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;

public sealed class ListarAnalisesComBancasDoProcessoQueryHandler(AcessoAsAnalisesDaFase acesso, IVerificadorDeAcesso verificador)
{
    public async Task<Result<AnalisesComBancasDoProcessoDto>> Handle(
        ListarAnalisesComBancasDoProcessoQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        AnalisesAlcancadasNoProcesso alcancadas = await acesso.ExigirNoProcessoAsync(
            verificador, query.ProcessoId, PermissaoSelecao.BancasConsultar,
            unidade => AcessoAoProcesso.ResourceDaFase(unidade, query.ProcessoId), cancellationToken).ConfigureAwait(false);

        return alcancadas.Resultado == ResultadoDoAcesso.Permitido
            ? Result<AnalisesComBancasDoProcessoDto>.Success(ProjecaoDasAnalisesDoProcesso.Da(alcancadas.Analises!))
            : Result<AnalisesComBancasDoProcessoDto>.Failure(
                AcessoAoProcesso.RecusaOuNaoEncontrado(alcancadas.Resultado, AcessoAoProcesso.NaoEncontrado()));
    }
}
