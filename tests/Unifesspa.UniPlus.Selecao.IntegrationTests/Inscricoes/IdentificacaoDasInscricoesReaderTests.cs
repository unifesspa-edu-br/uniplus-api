namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O nome de exibição e o CPF mascarado que outro módulo lê das inscrições de um processo.</summary>
[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class IdentificacaoDasInscricoesReaderTests(InscricaoDbFixture fixture)
{
    private static readonly PersonasDeTeste.PessoaFicticia Fernanda = PersonasDeTeste.Candidatas[0];
    private static readonly PersonasDeTeste.PessoaFicticia Kevin = PersonasDeTeste.Candidatas[1];

    [Fact(DisplayName = "Sai o nome social de quem o prefere e o civil dos demais, e o CPF já mascarado")]
    public async Task Ler_InscricoesDoProcesso_NomeDeExibicaoECpfMascarado()
    {
        Guid processo = Guid.CreateVersion7();
        NomesGravadosDeTeste gravados = new(fixture);
        Guid comSocial = await gravados.GravarAsync(processo, Fernanda, cifrado: true, desejaSocial: true, incluirSocial: true);
        Guid semSocial = await gravados.GravarAsync(processo, Kevin, cifrado: true);

        (IReadOnlyDictionary<Guid, string> nomes, IReadOnlyDictionary<Guid, string> cpfs) = await LerAsync(processo, comSocial, semSocial);

        nomes.Should().BeEquivalentTo(new Dictionary<Guid, string> { [comSocial] = "Ariel Drumond", [semSocial] = Kevin.Nome });
        cpfs.Should().BeEquivalentTo(new Dictionary<Guid, string> { [comSocial] = "***.598.363-**", [semSocial] = "***.573.503-**" });
    }

    [Fact(DisplayName = "A inscrição de outro processo não aparece")]
    public async Task Ler_InscricaoDeOutroProcesso_NaoAparece()
    {
        Guid inscricao = await new NomesGravadosDeTeste(fixture).GravarAsync(Guid.CreateVersion7(), Fernanda, cifrado: true);

        (IReadOnlyDictionary<Guid, string> nomes, IReadOnlyDictionary<Guid, string> cpfs) = await LerAsync(Guid.CreateVersion7(), inscricao);

        nomes.Should().BeEmpty();
        cpfs.Should().BeEmpty();
    }

    private async Task<(IReadOnlyDictionary<Guid, string> Nomes, IReadOnlyDictionary<Guid, string> Cpfs)> LerAsync(
        Guid processo, params Guid[] inscricoes)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        IdentificacaoDasInscricoesReader leitor = new(contexto, new ValorGravadoDaResposta(fixture.Encryption, new()));

        return (await leitor.LerNomesAsync(processo, inscricoes), await leitor.LerCpfsMascaradosAsync(processo, inscricoes));
    }
}
