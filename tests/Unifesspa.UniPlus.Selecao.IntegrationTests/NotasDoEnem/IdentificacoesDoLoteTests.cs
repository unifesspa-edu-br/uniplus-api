namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Trait("Category", "Integration")]
public sealed class IdentificacoesDoLoteTests : IClassFixture<InscricaoDbFixture>
{
    private readonly InscricaoDbFixture _fixture;

    public IdentificacoesDoLoteTests(InscricaoDbFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task ObterIdentificacoes_ListaVazia_DevolveDicionarioVazio()
    {
        await using UniPlusDbContext contexto = _fixture.CreateDbContext();
        LoteDeNotasDoEnemRepository repositorio = new(contexto, RepositoriosDaInscricaoDeTeste.Valores(_fixture));
        (await repositorio.ObterIdentificacoesAsync([])).Should().BeEmpty();
    }

    [Fact]
    public async Task ObterIdentificacoes_NomesEmTextoECifrados_DevolveNomesECpfsMascarados()
    {
        LotesDoEnemDeTeste.Escopo escopo = await LotesDoEnemDeTeste.NovoEscopoAsync(_fixture);
        NomesGravadosDeTeste nomes = new(_fixture);
        PersonasDeTeste.PessoaFicticia primeira = PersonasDeTeste.Candidatas[0];
        PersonasDeTeste.PessoaFicticia segunda = PersonasDeTeste.Candidatas[1];
        Guid primeiraId = await nomes.GravarAsync(escopo.ProcessoId, primeira, false);
        Guid segundaId = await nomes.GravarAsync(escopo.ProcessoId, segunda, true);
        await using UniPlusDbContext contexto = _fixture.CreateDbContext();
        LoteDeNotasDoEnemRepository repositorio = new(contexto, RepositoriosDaInscricaoDeTeste.Valores(_fixture));
        IReadOnlyDictionary<Guid, IdentificacaoDoInscrito> identificacoes = await repositorio.ObterIdentificacoesAsync([primeiraId, segundaId]);
        identificacoes.Should().HaveCount(2);
        ConferirIdentificacao(identificacoes[primeiraId], primeira);
        ConferirIdentificacao(identificacoes[segundaId], segunda);
        await ConferirInscritosAsync(repositorio, primeiraId, segundaId);
    }

    private static void ConferirIdentificacao(IdentificacaoDoInscrito identificacao, PersonasDeTeste.PessoaFicticia pessoa)
    {
        identificacao.Nome.Should().Be(pessoa.Nome);
        identificacao.CpfMascarado.Should().Be(Mascara(pessoa.Cpf));
    }

    private static async Task ConferirInscritosAsync(LoteDeNotasDoEnemRepository repositorio, Guid primeiraId, Guid segundaId)
    {
        IReadOnlyDictionary<Guid, InscritoDoLote> inscritos = await repositorio.ObterInscritosAsync([primeiraId, segundaId]);
        inscritos.Keys.Should().BeEquivalentTo(new[] { primeiraId, segundaId });
        inscritos.Values.Should().OnlyContain(i => i.NumeroDeInscricao != null);
    }

    private static string Mascara(string cpf) => $"***.{cpf[3..6]}.{cpf[6..9]}-**";
}
