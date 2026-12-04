namespace Unifesspa.UniPlus.Infrastructure.Core.Profile;

using System.Globalization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.ValueObjects;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Monta a lista de perfis que a pessoa tem por concessão vigente, com o escopo de cada um. O token
/// só identifica a pessoa (ADR-0152): o que ela pode fazer vem das concessões gravadas.
/// </summary>
internal static class PerfisConcedidosDoUsuario
{
    private static readonly StringComparer ComparadorDeTexto =
        StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true);

    /// <summary>
    /// Falha quando o token não traz emissor e <i>contaId</i> válidos: sem eles não há de quem listar.
    /// </summary>
    internal static async Task<Result<IReadOnlyList<PerfilConcedidoResponse>>> ListarAsync(
        string? emissor,
        string? contaId,
        IConcessoesAtivasDoSujeito concessoes,
        IUnidadeReader unidades,
        DateTimeOffset agora,
        CancellationToken cancellationToken)
    {
        Result<UsuarioRef> pessoa = UsuarioRef.From(emissor, contaId);
        if (pessoa.IsFailure)
        {
            return Result<IReadOnlyList<PerfilConcedidoResponse>>.Failure(pessoa.Error!);
        }

        IReadOnlyList<ConcessaoAtiva> gravadas = await concessoes.ListarAsync(pessoa.Value!, cancellationToken).ConfigureAwait(false);
        List<ConcessaoAtiva> vigentes = [.. gravadas.Where(c => c.VigenteEm(agora))];
        Dictionary<Guid, UnidadeView?> unidadesLidas = await LerUnidadesAsync(vigentes, unidades, cancellationToken).ConfigureAwait(false);
        return Result<IReadOnlyList<PerfilConcedidoResponse>>.Success(Ordenar(vigentes, unidadesLidas));
    }

    private static async Task<Dictionary<Guid, UnidadeView?>> LerUnidadesAsync(
        List<ConcessaoAtiva> vigentes, IUnidadeReader unidades, CancellationToken cancellationToken)
    {
        Dictionary<Guid, UnidadeView?> lidas = [];
        foreach (Guid id in vigentes.Where(static c => c.UnidadeId is not null).Select(static c => c.UnidadeId!.Value).Distinct())
        {
            lidas[id] = await unidades.ObterPorIdAsync(id, cancellationToken).ConfigureAwait(false);
        }

        return lidas;
    }

    private static IReadOnlyList<PerfilConcedidoResponse> Ordenar(
        List<ConcessaoAtiva> vigentes, Dictionary<Guid, UnidadeView?> unidades) =>
    [
        .. vigentes.Select(c => (Concessao: c, Unidade: c.UnidadeId is { } id ? unidades[id] : null))
            .OrderBy(static x => x.Concessao.PerfilNome, ComparadorDeTexto)
            .ThenBy(static x => x.Concessao.Institucional ? 0 : 1)
            .ThenBy(static x => x.Unidade is null ? 1 : 0)
            .ThenBy(static x => x.Unidade?.Sigla, ComparadorDeTexto)
            .Select(static x => MontarPerfil(x.Concessao, x.Unidade)),
    ];

    private static PerfilConcedidoResponse MontarPerfil(ConcessaoAtiva concessao, UnidadeView? unidade) =>
        new(concessao.ConcessaoId, concessao.PerfilId, concessao.PerfilNome,
            CodigoComRotulo<TipoDeEscopo>.De(concessao.Institucional ? TipoDeEscopo.Instituicao : TipoDeEscopo.Unidade),
            concessao.UnidadeId, unidade?.Sigla, unidade?.Nome, concessao.ValidaAte)
        { AguardaAceiteDoTermo = concessao.AguardaAceiteDoTermo };

}
