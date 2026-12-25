namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Titulares de uma banca, designados e em exercício desde trinta dias antes do instante do teste.</summary>
internal static class TitularesDeTeste
{
    /// <summary>A presidência e dois integrantes.</summary>
    internal static DesignacaoNaBanca[] Tres(Guid banca, DateTimeOffset agora) =>
        [Titular(banca, "a", agora, FuncaoNaBanca.Presidencia), Titular(banca, "b", agora), Titular(banca, "c", agora)];

    internal static DesignacaoNaBanca Titular(
        Guid banca, string conta, DateTimeOffset agora, FuncaoNaBanca funcao = FuncaoNaBanca.Integrante)
    {
        DateTimeOffset inicio = agora.AddDays(-30);
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(
            banca, new("emissor", conta, $"Pessoa {conta}"), TitularidadeNaBanca.Titular, funcao, inicio);
        designacao.Designar(Guid.CreateVersion7(), Guid.CreateVersion7(), new PessoaDaBanca("emissor", "autora"), inicio);
        return designacao;
    }
}
