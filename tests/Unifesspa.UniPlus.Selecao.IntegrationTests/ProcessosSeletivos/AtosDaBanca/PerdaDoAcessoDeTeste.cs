namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtosDaBanca;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

/// <summary>Como a pessoa deixa de ter acesso depois de já ter sido atendida.</summary>
public enum PerdaDoAcesso
{
    SaiuDaBanca,
    PerdeuAPermissao,
    InscreveuSeNoProcesso,
}

internal static class PerdaDoAcessoDeTeste
{
    /// <summary>Cada um dos casos com cada uma das formas de perder o acesso.</summary>
    internal static TheoryData<T, PerdaDoAcesso> ComCadaPerda<T>() where T : struct, Enum
    {
        TheoryData<T, PerdaDoAcesso> casos = [];
        foreach (T caso in Enum.GetValues<T>())
        {
            foreach (PerdaDoAcesso perda in Enum.GetValues<PerdaDoAcesso>())
            {
                casos.Add(caso, perda);
            }
        }

        return casos;
    }

    /// <summary>Quem está inscrito é informado do impedimento; nos outros casos a resposta é a do que não existe.</summary>
    internal static HttpStatusCode Recusa(this PerdaDoAcesso perda) =>
        perda == PerdaDoAcesso.InscreveuSeNoProcesso ? HttpStatusCode.Forbidden : HttpStatusCode.NotFound;

    internal static Task AplicarAsync(this PerdaDoAcesso perda, CascadingFixture fixture, LeituraPelaRotaDeTeste quem) => perda switch
    {
        PerdaDoAcesso.SaiuDaBanca => SairDaBancaAsync(fixture, quem.Pessoa.Conta),
        PerdaDoAcesso.PerdeuAPermissao => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, quem.Pessoa.Conta),
        PerdaDoAcesso.InscreveuSeNoProcesso => quem.InscreverPessoaAsync(),
        _ => throw new ArgumentOutOfRangeException(nameof(perda), perda, null),
    };

    private static async Task SairDaBancaAsync(CascadingFixture fixture, string conta)
    {
        await using MonolitoDbContext banco = AssuncaoPelaRotaDeTeste.CriarContexto(fixture);
        List<DesignacaoNaBanca> designacoes = await banco.Set<DesignacaoNaBanca>()
            .Where(d => d.Pessoa.ContaId == conta && d.RevogadaEm == null).ToListAsync();
        designacoes.Should().NotBeEmpty();
        PessoaDaBanca autora = new(TestAuthHandler.DefaultIssuer, "autora.ficticia.da.portaria");
        designacoes.ForEach(d => d.Revogar(autora, DateTimeOffset.UtcNow).IsSuccess.Should().BeTrue());
        await banco.SaveChangesAsync();
    }
}
