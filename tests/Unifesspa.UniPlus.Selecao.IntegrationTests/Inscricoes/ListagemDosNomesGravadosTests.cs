namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Application.Queries.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class ListagemDosNomesGravadosTests(InscricaoDbFixture fixture)
{
    [Fact]
    public async Task ListarEnviadas_NomesEmTextoECifrados_DevolveAmbos()
    {
        Guid processo = Guid.CreateVersion7();
        NomesGravadosDeTeste nomes = new(fixture);
        await nomes.GravarAsync(processo, PersonasDeTeste.Candidatas[0], false);
        await nomes.GravarAsync(processo, PersonasDeTeste.Candidatas[1], true);
        IReadOnlyList<ResumoDaInscricaoDoProcesso> resultado = await ListarAsync(processo);
        resultado.Select(r => r.Nome).Should().BeEquivalentTo(PersonasDeTeste.Candidatas[0].Nome, PersonasDeTeste.Candidatas[1].Nome);
    }

    [Fact]
    public async Task ListarEnviadas_NomeSocialCifradoPreferido_DevolveSocial()
    {
        Guid processo = Guid.CreateVersion7();
        await new NomesGravadosDeTeste(fixture).GravarAsync(processo, PersonasDeTeste.Candidatas[0], true, true, true);
        (await ListarAsync(processo)).Single().Nome.Should().Be("Ariel Drumond");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ListarEnviadas_NomeSocialSemPreferencia_DevolveCivil(bool cifrado)
    {
        Guid processo = Guid.CreateVersion7();
        NomesGravadosDeTeste nomes = new(fixture);
        await nomes.GravarAsync(processo, PersonasDeTeste.Candidatas[0], cifrado, false, true);
        await nomes.GravarAsync(processo, PersonasDeTeste.Candidatas[1], cifrado, null, true);
        (await ListarAsync(processo)).Select(r => r.Nome).Should().BeEquivalentTo(PersonasDeTeste.Candidatas[0].Nome, PersonasDeTeste.Candidatas[1].Nome);
    }

    [Fact]
    public async Task ListarEnviadas_SemNome_DevolveNomeNulo()
    {
        Guid processo = Guid.CreateVersion7();
        await new NomesGravadosDeTeste(fixture).GravarAsync(processo, PersonasDeTeste.Candidatas[0], false, incluirNome: false);
        (await ListarAsync(processo)).Single().Nome.Should().BeNull();
    }

    [Fact]
    public async Task ListarEnviadas_VersaoForaDaDecisao_OmiteNome()
    {
        Guid processo = Guid.CreateVersion7();
        Guid permitida = Guid.CreateVersion7();
        Guid fora = Guid.CreateVersion7();
        NomesGravadosDeTeste nomes = new(fixture);
        Guid dentroId = await nomes.GravarAsync(processo, PersonasDeTeste.Candidatas[0], true, versaoFormulario: permitida);
        Guid foraId = await nomes.GravarAsync(processo, PersonasDeTeste.Candidatas[1], true, versaoFormulario: fora);
        CenarioDaInscricaoGravada cenario = new(fixture);
        await using UniPlusDbContext contexto = cenario.CriarDbContext();
        (IReadOnlyList<ResumoDaInscricaoDoProcesso> itens, _, _) = await cenario.Repositorio(contexto).ListarEnviadasDoProcessoAsync(
            processo, null, null, 10, PaginationDirection.Next, new DadosPessoaisLidosNaListagem(true, false, [permitida]));
        itens.Single(i => i.Id == dentroId).Nome.Should().Be(PersonasDeTeste.Candidatas[0].Nome);
        itens.Single(i => i.Id == foraId).Nome.Should().BeNull();
    }

    private async Task<IReadOnlyList<ResumoDaInscricaoDoProcesso>> ListarAsync(Guid processo)
    {
        CenarioDaInscricaoGravada cenario = new(fixture);
        await using UniPlusDbContext contexto = cenario.CriarDbContext();
        (IReadOnlyList<ResumoDaInscricaoDoProcesso> inscricoes, _, _) = await cenario.Repositorio(contexto).ListarEnviadasDoProcessoAsync(
            processo, null, null, 10, PaginationDirection.Next, new DadosPessoaisLidosNaListagem(Nome: true, Cpf: false));
        return inscricoes;
    }
}
