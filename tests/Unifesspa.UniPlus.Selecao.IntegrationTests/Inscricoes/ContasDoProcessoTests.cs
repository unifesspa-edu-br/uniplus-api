namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class ContasDoProcessoTests(InscricaoDbFixture fixture)
{
    [Fact]
    public async Task ObterContasPorProcessoECpf_SituacoesEOutrosDados_ProjetaContasDistintas()
    {
        Guid processo = Guid.CreateVersion7();
        CenarioDaInscricaoGravada cenario = new(fixture);
        await GravarCanceladaAsync(cenario, processo, "conta-1", "001101");
        await GravarCanceladaAsync(cenario, processo, "conta-outra", "001102");
        await cenario.GravarAsync(CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.FernandaDrumond, processo));
        await cenario.GravarAsync(CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.KevinCarvalho, processo, "outro-cpf"));
        await cenario.GravarAsync(CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7(), "outro-processo"));
        await ConferirContasAsync(processo);
    }

    private static async Task GravarCanceladaAsync(CenarioDaInscricaoGravada cenario, Guid processo, string conta, string numero)
    {
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.FernandaDrumond, processo, conta);
        CenarioDaInscricaoGravada.Enviar(inscricao, numero).IsSuccess.Should().BeTrue();
        await cenario.GravarAsync(inscricao);
        await using UniPlusDbContext contexto = cenario.CriarDbContext();
        Inscricao lida = (await cenario.Repositorio(contexto).ObterPorIdAsync(inscricao.Id))!;
        lida.Cancelar(null, conta, DateTimeOffset.UtcNow, CenarioDaInscricaoGravada.PrecondicaoDe(lida)).IsSuccess.Should().BeTrue();
        await cenario.Repositorio(contexto).AtualizarAsync(lida);
        await contexto.SaveChangesAsync();
    }

    private async Task ConferirContasAsync(Guid processo)
    {
        GuardaDasProjecoesDaInscricao guarda = new("contas");
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>(UniPlusDbContextOptionsExtensions.BuildDesignTimeOptions<MonolitoDbContext>(UniPlusDbContext.EsquemaDaPlataforma))
            .UseNpgsql(fixture.ConnectionString).AddInterceptors(guarda).Options;
        await using MonolitoDbContext contexto = new(opcoes);
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        IReadOnlyList<string> contas = await RepositoriosDaInscricaoDeTeste.Consultas(contexto, fixture, cifra)
            .ObterContasPorProcessoECpfAsync(processo, PersonasDeTeste.FernandaDrumond);
        contas.Should().BeEquivalentTo(["conta-1", "conta-outra"]);
        guarda.Consultas.Should().Be(1);
        await cifra.DidNotReceiveWithAnyArgs().DecryptAsync(default!, default!, default);
    }

}
