namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Assinantes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Readers;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

/// <summary>
/// A leitura entre módulos das pessoas que assinam, contra Postgres real (ADR-0056, ADR-0193): devolve as inativas,
/// omite as removidas e as sem conta vinculada, e diz se o aceite está vigente.
/// </summary>
[Collection(ConfiguracaoDbCollection.Name)]
public sealed class AssinanteReaderTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Instante = new(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly ConfiguracaoDbFixture _fixture;

    public AssinanteReaderTests(ConfiguracaoDbFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => RegistrosDeAssinanteDeTeste.ApagarTudoAsync(_fixture.ConnectionString);

    public Task DisposeAsync() => RegistrosDeAssinanteDeTeste.ApagarTudoAsync(_fixture.ConnectionString);

    [Fact(DisplayName = "Pessoa ativa com o aceite da revisão atual volta com aceite vigente")]
    public async Task ListarPorCodigos_AtivaComAceiteVigente_VoltaVigente()
    {
        CadastroDeAssinanteRecord pessoa = RegistrosDeAssinanteDeTeste.ComAceite(1, "emissor-a", "conta-1", Instante);
        await GravarAsync(pessoa);

        IReadOnlyList<AssinanteView> lidas = await ListarAsync("conta-1");

        lidas.Should().ContainSingle().Which.Should().Be(new AssinanteView("conta-1", pessoa.Nome, pessoa.UnidadeId, true, true));
    }

    [Fact(DisplayName = "Pessoa com nova revisão do aceite pendente volta sem aceite vigente")]
    public async Task ListarPorCodigos_RevisaoNovaPendente_VoltaSemAceiteVigente()
    {
        CadastroDeAssinanteRecord pessoa = RegistrosDeAssinanteDeTeste.ComAceite(2, "emissor-a", "conta-2", Instante);
        pessoa.RevisaoDoAceite = 2;
        await GravarAsync(pessoa);

        IReadOnlyList<AssinanteView> lidas = await ListarAsync("conta-2");

        lidas.Should().ContainSingle().Which.Should().Match<AssinanteView>(v => v.Ativo && !v.AceiteVigente);
    }

    [Fact(DisplayName = "Pessoa inativa volta, sem ativo e sem aceite vigente")]
    public async Task ListarPorCodigos_Inativa_VoltaInativa()
    {
        CadastroDeAssinanteRecord pessoa = RegistrosDeAssinanteDeTeste.ComAceite(3, "emissor-a", "conta-3", Instante);
        pessoa.Situacao = RegistrosDeAssinanteDeTeste.Inativa;
        await GravarAsync(pessoa);

        IReadOnlyList<AssinanteView> lidas = await ListarAsync("conta-3");

        lidas.Should().ContainSingle().Which.Should().Match<AssinanteView>(v => !v.Ativo && !v.AceiteVigente);
    }

    [Fact(DisplayName = "Pessoa sem conta vinculada e código desconhecido não voltam")]
    public async Task ListarPorCodigos_SemContaECodigoDesconhecido_NaoVoltam()
    {
        await GravarAsync(RegistrosDeAssinanteDeTeste.Novo(cpfIndice: 4));

        IReadOnlyList<AssinanteView> lidas = await ListarAsync("conta-4", string.Empty);

        lidas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Pessoa removida não volta")]
    public async Task ListarPorCodigos_Removida_NaoVolta()
    {
        CadastroDeAssinanteRecord removida = RegistrosDeAssinanteDeTeste.Novo(cpfIndice: 6);
        removida.MarkAsDeleted("teste", Instante);
        await GravarAsync(removida);

        IReadOnlyList<AssinanteView> lidas = await ListarAsync("conta-6");

        lidas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Código repetido no pedido devolve a pessoa uma só vez")]
    public async Task ListarPorCodigos_CodigoRepetido_VoltaUmaVez()
    {
        await GravarAsync(RegistrosDeAssinanteDeTeste.ComAceite(5, "emissor-a", "conta-5", Instante));

        IReadOnlyList<AssinanteView> lidas = await ListarAsync("conta-5", "conta-5");

        lidas.Should().ContainSingle();
    }

    [Fact(DisplayName = "Lista de códigos vazia não consulta nada e devolve lista vazia")]
    public async Task ListarPorCodigos_ListaVazia_DevolveVazio()
    {
        IReadOnlyList<AssinanteView> lidas = await ListarAsync();

        lidas.Should().BeEmpty();
    }

    private async Task GravarAsync(CadastroDeAssinanteRecord registro)
    {
        await using UniPlusDbContext contexto = _fixture.CreateDbContext(userId: "admin-a");
        contexto.CadastroDeAssinantes.Add(registro);
        await contexto.SaveChangesAsync();
    }

    private async Task<IReadOnlyList<AssinanteView>> ListarAsync(params string[] codigos)
    {
        await using UniPlusDbContext contexto = _fixture.CreateDbContext(userId: null);
        return await new AssinanteReader(contexto).ListarPorCodigosAsync(codigos);
    }
}
