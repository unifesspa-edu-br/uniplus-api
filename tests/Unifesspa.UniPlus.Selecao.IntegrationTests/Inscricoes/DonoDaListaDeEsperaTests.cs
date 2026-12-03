namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDaInscricaoGravada;

public sealed class DonoDaListaDeEsperaTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Obter_IndicacaoDeOutroDono_RecusaAntesDeDecifrar(bool mesmoCpf)
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        PreenchimentoDoCandidato pedido = PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(OfertaDoProcesso, null, OfertaDoProcesso),
            new Dictionary<string, JsonElement>(), SemGrupos(), []);
        inscricao.Salvar(pedido, Admitidas with { OpcoesDeCurso = new(1, true) }, PrecondicaoDe(inscricao)).IsSuccess.Should().BeTrue();
        await new CenarioDaInscricaoGravada(fixture).GravarAsync(inscricao);
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        await using UniPlusDbContext db = fixture.CreateDbContext();
        InscricaoDoDono dono = new(RepositoriosDaInscricaoDeTeste.Consultas(db, fixture, cifra), Usuario(mesmoCpf));

        Result<Inscricao> resultado = await dono.ObterAsync(inscricao.Id, CancellationToken.None);

        resultado.Error!.Code.Should().Be(mesmoCpf ? "Inscricao.DonoDivergente" : "Inscricao.NaoEncontrada");
        resultado.Error.Message.Should().NotContain(OfertaDoProcesso.ToString());
        await cifra.DidNotReceiveWithAnyArgs().DecryptAsync(default!, default!, default);
    }

    private static IUserContext Usuario(bool mesmoCpf)
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.Cpf.Returns((mesmoCpf ? PersonasDeTeste.FernandaDrumond : PersonasDeTeste.KevinCarvalho).Valor);
        usuario.UserId.Returns("outra-conta");
        return usuario;
    }
}
