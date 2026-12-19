namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Modalidades;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Readers;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

[Collection(ConfiguracaoDbCollection.Name)]
public sealed class ModalidadeReaderPorCodigosTests(ConfiguracaoDbFixture fixture)
{
    [Fact(DisplayName = "A leitura devolve somente os códigos pedidos, em ordem")]
    public async Task ListarVivosPorCodigosAsync_DevolveSoOsPedidosOrdenados()
    {
        IReadOnlyList<ModalidadeView> cadastros = await ListarAsync("LB_PPI", "AC");
        cadastros.Select(c => c.Codigo).Should().Equal("AC", "LB_PPI");
        cadastros.Should().OnlyContain(c => c.Id != Guid.Empty);
    }

    [Fact(DisplayName = "A leitura não devolve código inexistente ou inválido")]
    public async Task ListarVivosPorCodigosAsync_CodigoSemCadastro_NaoVolta()
    {
        IReadOnlyList<ModalidadeView> cadastros = await ListarAsync("AC", "INEXISTENTE", " AC ", string.Empty, "AC\0");
        cadastros.Select(c => c.Codigo).Should().Equal("AC");
    }

    [Fact(DisplayName = "A leitura não devolve cadastro removido")]
    public async Task ListarVivosPorCodigosAsync_CadastroRemovido_NaoVolta()
    {
        await using UniPlusDbContext context = fixture.CreateDbContext("admin-a");
        await using IDbContextTransaction transacao = await context.Database.BeginTransactionAsync();
        Modalidade removida = await context.Modalidades.SingleAsync(m => m.Codigo == CodigoModalidade.Criar("AC_PCD").Value!);
        context.Modalidades.Remove(removida);
        await context.SaveChangesAsync();
        IReadOnlyList<ModalidadeView> cadastros = await new ModalidadeReader(context).ListarVivosPorCodigosAsync(["AC", "AC_PCD"]);
        cadastros.Select(c => c.Codigo).Should().Equal("AC");
    }

    [Fact(DisplayName = "Códigos repetidos devolvem cada cadastro uma só vez")]
    public async Task ListarVivosPorCodigosAsync_CodigosRepetidos_DevolveUmaVezCadaCadastro()
    {
        IReadOnlyList<ModalidadeView> cadastros = await ListarAsync("AC", "LB_PPI", "AC");
        cadastros.Select(c => c.Codigo).Should().Equal("AC", "LB_PPI");
    }

    [Fact(DisplayName = "A leitura sem códigos não devolve cadastro")]
    public async Task ListarVivosPorCodigosAsync_SemCodigos_DevolveListaVazia()
    {
        (await ListarAsync()).Should().BeEmpty();
    }

    private async Task<IReadOnlyList<ModalidadeView>> ListarAsync(params string[] codigos)
    {
        await using UniPlusDbContext context = fixture.CreateDbContext(userId: null);
        return await new ModalidadeReader(context).ListarVivosPorCodigosAsync(codigos);
    }
}
