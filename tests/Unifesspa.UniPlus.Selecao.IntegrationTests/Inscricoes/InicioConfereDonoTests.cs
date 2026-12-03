namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class InicioConfereDonoTests(InscricaoDbFixture fixture)
{
    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public async Task IniciarAsync_ContaDivergente_ConsultaSomenteProjecoes(bool cancelada, int quantidade)
    {
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        CenarioDaInscricaoGravada cenario = new(fixture);
        if (cancelada) CenarioDaInscricaoGravada.Enviar(inscricao, "001103").IsSuccess.Should().BeTrue();
        await cenario.GravarAsync(inscricao);
        if (cancelada) await cenario.CancelarAsync(inscricao.Id, null, DateTimeOffset.UtcNow);
        int antes = await ContarAsync(inscricao.ProcessoSeletivoId);
        await ConferirRecusaAsync(inscricao, quantidade);
        (await ContarAsync(inscricao.ProcessoSeletivoId)).Should().Be(antes);
    }

    [Fact]
    public async Task IniciarAsync_MesmaConta_LeConteudoAposConferirDono()
    {
        CenarioDeInscricaoPublicada cenario = new(fixture);
        await using UniPlusDbContext gravacao = fixture.CreateDbContext();
        ProcessoSeletivo processo = ProcessosDeInscricaoDeTeste.ProcessoComFormulariosObrigatorios(
            "Consulta do dono", ("COMPLEMENTO", "CAMPO_EXTRA"));
        (Guid processoId, InscricaoDto original) = await cenario.PublicarEIniciarAsync(gravacao, processo, PersonasDeTeste.FernandaDrumond);
        GuardaDasProjecoesDaInscricao guarda = new("dono") { PermitirConteudo = true };
        await using MonolitoDbContext contexto = Contexto(guarda);
        IUniPlusEncryptionService cifra = CifraObservada();
        Result<InscricaoDto> resultado = await cenario.IniciarRascunhoAsync(contexto, processoId,
            CenarioDeInscricaoPublicada.UsuarioComCpf(PersonasDeTeste.FernandaDrumond), cifra: cifra);
        await ConferirLeituraAsync(resultado, original, guarda, cifra);
    }

    private static async Task ConferirLeituraAsync(Result<InscricaoDto> resultado, InscricaoDto original,
        GuardaDasProjecoesDaInscricao guarda, IUniPlusEncryptionService cifra)
    {
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Id.Should().Be(original.Id);
        guarda.LeiturasDeConteudo.Should().BeGreaterThan(0);
        await cifra.Received().DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>());
    }

    private IUniPlusEncryptionService CifraObservada()
    {
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        cifra.DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns(c => fixture.Encryption.DecryptAsync(c.ArgAt<string>(0), c.ArgAt<byte[]>(1), c.ArgAt<CancellationToken>(2)));
        return cifra;
    }

    private MonolitoDbContext Contexto(GuardaDasProjecoesDaInscricao guarda)
    {
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>(
            UniPlusDbContextOptionsExtensions.BuildDesignTimeOptions<MonolitoDbContext>(UniPlusDbContext.EsquemaDaPlataforma))
            .UseNpgsql(fixture.ConnectionString).AddInterceptors(guarda).Options;
        return new MonolitoDbContext(opcoes);
    }

    private async Task<int> ContarAsync(Guid processo)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        return await contexto.Set<InscricaoRecord>().CountAsync(i => i.ProcessoSeletivoId == processo);
    }

    private async Task ConferirRecusaAsync(Inscricao inscricao, int quantidade)
    {
        GuardaDasProjecoesDaInscricao guarda = quantidade == 1 ? new("dono") : new("dono", "contas");
        await using MonolitoDbContext contexto = Contexto(guarda);
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.Cpf.Returns(PersonasDeTeste.FernandaDrumond.Valor);
        usuario.UserId.Returns("outra-conta");
        Result<InscricaoDto> resultado = await new CenarioDeInscricaoPublicada(fixture)
            .IniciarRascunhoAsync(contexto, inscricao.ProcessoSeletivoId, usuario, cifra: cifra);
        resultado.Error!.Code.Should().Be("Inscricao.DonoDivergente");
        guarda.Consultas.Should().Be(quantidade);
        await cifra.DidNotReceiveWithAnyArgs().DecryptAsync(default!, default!, default);
    }

}
