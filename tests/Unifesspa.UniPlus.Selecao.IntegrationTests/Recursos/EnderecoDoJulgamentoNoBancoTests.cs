namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

[Trait("Category", "Integration")]
public sealed class EnderecoDoJulgamentoNoBancoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact]
    public async Task ObterEnderecoAsync_DaFase_DevolveEndereco()
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        EnderecoDoJulgamento? endereco = await Repositorio(contexto).ObterEnderecoAsync(cenario.Identificadores["processo"], cenario.Identificadores["julgamento"]);
        endereco.Should().Be(new EnderecoDoJulgamento(cenario.Identificadores["processo"], LugarDaDecisao.DaFase(cenario.Identificadores["fase"])));
        contexto.ChangeTracker.Entries().Should().BeEmpty();
    }

    [Fact]
    public async Task ObterEnderecoAsync_DaEtapa_DevolveEndereco()
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);
        Guid julgamento = Guid.CreateVersion7();
        Guid etapa = Guid.CreateVersion7();
        await cenario.IncluirAsync("julgamentos_de_recurso", $"id='{julgamento}'; anterior_id=NULL; tipo_fase_origem_id=NULL; etapa_processo_id='{etapa}'");
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        EnderecoDoJulgamento? endereco = await Repositorio(contexto).ObterEnderecoAsync(cenario.Identificadores["processo"], julgamento);
        endereco.Should().Be(new EnderecoDoJulgamento(cenario.Identificadores["processo"], LugarDaDecisao.DaEtapa(etapa)));
        contexto.ChangeTracker.Entries().Should().BeEmpty();
    }

    [Fact]
    public async Task ObterEnderecoAsync_Inexistente_DevolveNulo()
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        (await Repositorio(contexto).ObterEnderecoAsync(cenario.Identificadores["processo"], Guid.CreateVersion7())).Should().BeNull();
    }

    [Fact]
    public async Task ObterEnderecoAsync_DeOutroProcesso_DevolveNulo()
    {
        CenarioDoJulgamentoGravado cenario = await CenarioDoJulgamentoGravado.CriarAsync(fixture);
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        (await Repositorio(contexto).ObterEnderecoAsync(cenario.Identificadores["processo"], cenario.Identificadores["julgamentoDeOutroProcesso"]))
            .Should().BeNull();
    }

    private static JulgamentosDeRecursoRepository Repositorio(UniPlusDbContext contexto) =>
        new(contexto, Substitute.For<IUniPlusEncryptionService>(), Substitute.For<IUniPlusBlindIndexService>());
}
