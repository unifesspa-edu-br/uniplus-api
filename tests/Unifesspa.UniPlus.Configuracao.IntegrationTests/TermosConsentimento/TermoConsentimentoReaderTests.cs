namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.TermosConsentimento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Readers;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// O leitor cross-módulo das versões de termo (UNI-REQ-0086), contra Postgres real: é por ele que
/// a Seleção congela o conteúdo do termo que o formulário exige.
/// </summary>
[Collection(ConfiguracaoDbCollection.Name)]
public sealed class TermoConsentimentoReaderTests
{
    private const string AdminA = "admin-a";
    private static readonly DateTimeOffset Agora = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly ConfiguracaoDbFixture _fixture;

    public TermoConsentimentoReaderTests(ConfiguracaoDbFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "As versões pedidas voltam com o conteúdo e a forma de aceite em token; a de termo removido, não")]
    public async Task ListarVersoesAsync_DevolveConteudoEOmiteTermoRemovido()
    {
        (TermoConsentimento vivo, TermoConsentimentoVersao versaoViva) = Promovido($"Autorização de consulta {Guid.NewGuid():N}", "A_DEFINIR");
        (TermoConsentimento removido, TermoConsentimentoVersao versaoRemovida) = Promovido($"Termo retirado {Guid.NewGuid():N}", "REGISTRO_SEM_ENDERECO_IP");
        await GravarUmVivoEUmRemovidoAsync(vivo, removido);
        await using UniPlusDbContext readCtx = _fixture.CreateDbContext(userId: null);
        TermoConsentimentoReader reader = new(readCtx);

        IReadOnlyList<VersaoTermoConsentimentoView> versoes =
            await reader.ListarVersoesAsync([versaoViva.Id, versaoRemovida.Id], CancellationToken.None);

        versoes.Should().ContainSingle().Which.Should().BeEquivalentTo(new VersaoTermoConsentimentoView(
            vivo.Id, versaoViva.Id, vivo.Codigo.Valor, 1, vivo.Nome, "Texto do termo", "Lei 13.709/2018", FormaAceite.ADefinir, versaoViva.Hash));
    }

    [Fact(DisplayName = "A versão sai pelo código do termo vivo e pelo número; código ou número desconhecido, malformado ou de termo removido, não")]
    public async Task ObterVersaoPorCodigoENumeroAsync_EncontraSoOQueEstaVivo()
    {
        (TermoConsentimento vivo, TermoConsentimentoVersao versao) = Promovido($"Termo vivo {Guid.NewGuid():N}", "A_DEFINIR");
        (TermoConsentimento removido, _) = Promovido($"Termo removido {Guid.NewGuid():N}", "A_DEFINIR");
        await GravarUmVivoEUmRemovidoAsync(vivo, removido);
        await using UniPlusDbContext readCtx = _fixture.CreateDbContext(userId: null);
        TermoConsentimentoReader reader = new(readCtx);

        VersaoTermoConsentimentoView? encontrada = await reader.ObterVersaoPorCodigoENumeroAsync(vivo.Codigo.Valor, 1, CancellationToken.None);

        encontrada.Should().NotBeNull();
        (encontrada!.VersaoId, encontrada.TermoId, encontrada.Numero).Should().Be((versao.Id, vivo.Id, 1));
        await ConferirQueNaoEncontraAsync(reader, vivo.Codigo.Valor, removido.Codigo.Valor);
    }

    [Fact(DisplayName = "Pares cruzados: pedidos (A,1) e (B,2), voltam só esses; não voltam (A,2) nem (B,1)")]
    public async Task ListarVersoesPorCodigoENumeroAsync_DevolveSoOParExatoPedido()
    {
        (TermoConsentimento a, TermoConsentimentoVersao a1) = Promovido($"Termo da Ana {Guid.NewGuid():N}", "A_DEFINIR");
        (TermoConsentimento b, TermoConsentimentoVersao b1) = Promovido($"Termo do Bruno {Guid.NewGuid():N}", "A_DEFINIR");
        TermoConsentimentoVersao a2 = PromoverDeNovo(a);
        TermoConsentimentoVersao b2 = PromoverDeNovo(b);
        await GravarAsync(a, b);
        await using UniPlusDbContext readCtx = _fixture.CreateDbContext(userId: null);
        TermoConsentimentoReader reader = new(readCtx);

        IReadOnlyList<VersaoTermoConsentimentoView> versoes = await reader.ListarVersoesPorCodigoENumeroAsync(
            [(a.Codigo.Valor, 1), (b.Codigo.Valor, 2)], CancellationToken.None);

        versoes.Select(v => v.VersaoId).Should().BeEquivalentTo([a1.Id, b2.Id]);
        versoes.Select(v => v.VersaoId).Should().NotContain([a2.Id, b1.Id]);
    }

    [Fact(DisplayName = "Par inexistente, malformado ou de termo removido não volta; lista vazia devolve vazio")]
    public async Task ListarVersoesPorCodigoENumeroAsync_OmiteOQueNaoExiste()
    {
        (TermoConsentimento vivo, TermoConsentimentoVersao versao) = Promovido($"Termo da Carla {Guid.NewGuid():N}", "A_DEFINIR");
        (TermoConsentimento removido, _) = Promovido($"Termo removido {Guid.NewGuid():N}", "A_DEFINIR");
        await GravarUmVivoEUmRemovidoAsync(vivo, removido);
        await using UniPlusDbContext readCtx = _fixture.CreateDbContext(userId: null);
        TermoConsentimentoReader reader = new(readCtx);

        IReadOnlyList<VersaoTermoConsentimentoView> versoes = await reader.ListarVersoesPorCodigoENumeroAsync(
            [(vivo.Codigo.Valor, 1), (vivo.Codigo.Valor, 9), (removido.Codigo.Valor, 1), ("codigo malformado", 1)], CancellationToken.None);

        versoes.Should().ContainSingle().Which.VersaoId.Should().Be(versao.Id);
        (await reader.ListarVersoesPorCodigoENumeroAsync([], CancellationToken.None)).Should().BeEmpty();
    }

    private async Task GravarAsync(params TermoConsentimento[] termos)
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(AdminA);
        ctx.TermosConsentimento.AddRange(termos);
        await ctx.SaveChangesAsync();
    }

    private async Task GravarUmVivoEUmRemovidoAsync(TermoConsentimento vivo, TermoConsentimento removido)
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(AdminA);
        ctx.TermosConsentimento.AddRange(vivo, removido);
        await ctx.SaveChangesAsync();

        removido.MarkAsDeleted(AdminA, Agora);
        await ctx.SaveChangesAsync();
    }

    private static async Task ConferirQueNaoEncontraAsync(TermoConsentimentoReader reader, string codigoVivo, string codigoRemovido)
    {
        (await reader.ObterVersaoPorCodigoENumeroAsync(codigoVivo, 2, CancellationToken.None)).Should().BeNull();
        (await reader.ObterVersaoPorCodigoENumeroAsync("INEXISTENTE_" + Guid.NewGuid().ToString("N").ToUpperInvariant(), 1, CancellationToken.None)).Should().BeNull();
        (await reader.ObterVersaoPorCodigoENumeroAsync("codigo malformado", 1, CancellationToken.None)).Should().BeNull();
        (await reader.ObterVersaoPorCodigoENumeroAsync(codigoRemovido, 1, CancellationToken.None)).Should().BeNull();
    }

    private static TermoConsentimentoVersao PromoverDeNovo(TermoConsentimento termo)
    {
        termo.MarcarRevisado("usuario.revisor", Agora);
        return termo.Promover("usuario.revisor", Agora).Value!;
    }

    private static (TermoConsentimento Termo, TermoConsentimentoVersao Versao) Promovido(string nome, string formaAceite)
    {
        TermoConsentimento termo = TermoConsentimento.Criar(nome, "Texto do termo", "Lei 13.709/2018", formaAceite).Value!;
        termo.MarcarRevisado("usuario.revisor", Agora);
        return (termo, termo.Promover("usuario.revisor", Agora).Value!);
    }
}
