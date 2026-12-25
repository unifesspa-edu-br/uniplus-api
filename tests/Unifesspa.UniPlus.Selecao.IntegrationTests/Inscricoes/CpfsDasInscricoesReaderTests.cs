namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O CPF que a consulta ao sistema acadêmico lê das inscrições de um processo.</summary>
[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class CpfsDasInscricoesReaderTests(InscricaoDbFixture fixture)
{
    private static readonly PersonasDeTeste.PessoaFicticia Fernanda = PersonasDeTeste.Candidatas[0];
    private static readonly PersonasDeTeste.PessoaFicticia Kevin = PersonasDeTeste.Candidatas[1];

    [Fact(DisplayName = "Só saem os CPFs das inscrições pedidas que são do processo")]
    public async Task Ler_InscricoesPedidas_SoAsDoProcesso()
    {
        Guid processo = Guid.CreateVersion7();
        NomesGravadosDeTeste gravados = new(fixture);
        Guid pedida = await gravados.GravarAsync(processo, Fernanda, cifrado: true);
        await gravados.GravarAsync(processo, Kevin, cifrado: true);
        Guid deOutroProcesso = await gravados.GravarAsync(Guid.CreateVersion7(), Kevin, cifrado: true);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();

        IReadOnlyDictionary<Guid, Cpf> lidos = await new CpfsDasInscricoesReader(
            contexto, new ValorGravadoDaResposta(fixture.Encryption, new())).LerAsync(processo, [pedida, deOutroProcesso], CancellationToken.None);

        lidos.Should().BeEquivalentTo(new Dictionary<Guid, Cpf> { [pedida] = Cpf.Criar(Fernanda.Cpf).Value! });
    }
}
