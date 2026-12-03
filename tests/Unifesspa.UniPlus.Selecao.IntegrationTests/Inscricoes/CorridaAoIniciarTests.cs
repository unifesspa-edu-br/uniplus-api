namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Data.Common;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class CorridaAoIniciarTests(InscricaoDbFixture fixture)
{
    [Theory]
    [InlineData("conta-fernanda-drumond", false)]
    [InlineData("outra-conta", false)]
    [InlineData("conta-fernanda-drumond", true)]
    public async Task Iniciar_ColisaoNoIndice_ConfereVencedora(string contaVencedora, bool descartar)
    {
        Guid processo = await PublicarAsync();
        InterceptadorDaCorrida corrida = new(fixture, processo, contaVencedora, descartar);
        await using MonolitoDbContext contexto = Contexto(corrida);
        IUniPlusEncryptionService cifra = CifraObservada();
        Result<InscricaoDto> resultado = await new CenarioDeInscricaoPublicada(fixture).IniciarRascunhoAsync(
            contexto, processo, CenarioDeInscricaoPublicada.UsuarioComCpf(PersonasDeTeste.FernandaDrumond), cifra: cifra);
        corrida.Vencedora.Should().NotBeNull();
        await ConferirAsync(resultado, corrida, cifra, contaVencedora, descartar);
        (await ContarAtivasAsync(processo)).Should().Be(descartar ? 0 : 1);
    }

    private async Task<Guid> PublicarAsync()
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        ProcessoSeletivo processo = ProcessosDeInscricaoDeTeste.ProcessoComFormulariosObrigatorios(
            "Corrida de inscrição", ("COMPLEMENTO", "CAMPO_EXTRA"));
        return (await PublicacaoDoProcessoDeTeste.PublicarEDivulgarAsync(db, processo)).ProcessoId;
    }

    private static async Task ConferirAsync(Result<InscricaoDto> resultado, InterceptadorDaCorrida corrida,
        IUniPlusEncryptionService cifra, string conta, bool descartar)
    {
        corrida.Colisoes.Should().Be(1);
        corrida.ReleiturasDoDono.Should().Be(1);
        if (descartar || conta == "outra-conta")
        {
            await ConferirRecusaAsync(resultado, corrida, cifra, descartar);
            return;
        }
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Id.Should().Be(corrida.Vencedora!.Id);
        await cifra.Received().DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>());
    }

    private static async Task ConferirRecusaAsync(Result<InscricaoDto> resultado, InterceptadorDaCorrida corrida,
        IUniPlusEncryptionService cifra, bool descartar)
    {
        resultado.Error!.Code.Should().Be(descartar ? "Inscricao.CorridaInconsistente" : "Inscricao.DonoDivergente");
        corrida.ConteudoAposReleitura.Should().Be(0);
        await cifra.DidNotReceiveWithAnyArgs().DecryptAsync(default!, default!, default);
    }

    private async Task<int> ContarAtivasAsync(Guid processo)
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        return await db.Set<InscricaoRecord>().CountAsync(i => i.ProcessoSeletivoId == processo && i.Situacao != SituacaoInscricao.Cancelada);
    }

    private IUniPlusEncryptionService CifraObservada()
    {
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        cifra.DecryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns(c => fixture.Encryption.DecryptAsync(c.ArgAt<string>(0), c.ArgAt<byte[]>(1), c.ArgAt<CancellationToken>(2)));
        return cifra;
    }

    private MonolitoDbContext Contexto(DbCommandInterceptor interceptor)
    {
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>(
            UniPlusDbContextOptionsExtensions.BuildDesignTimeOptions<MonolitoDbContext>(UniPlusDbContext.EsquemaDaPlataforma))
            .UseNpgsql(fixture.ConnectionString).AddInterceptors(interceptor).Options;
        return new MonolitoDbContext(opcoes);
    }
}
