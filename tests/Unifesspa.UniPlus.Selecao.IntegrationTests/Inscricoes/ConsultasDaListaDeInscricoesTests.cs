namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class ConsultasDaListaDeInscricoesTests(InscricaoDbFixture fixture)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Listar_DobrarInscricoesPorProcesso_NaoAumentaConsultas(bool anterior)
    {
        string conta = Guid.NewGuid().ToString();
        (Guid processo, Guid versao) primeiro = await PublicarAsync(anterior);
        (Guid processo, Guid versao) segundo = await PublicarAsync(false);
        await GravarCanceladaAsync(primeiro, conta);
        await GravarCanceladaAsync(segundo, conta);
        await ConferirListaAsync(conta, 2, anterior ? 6 : 5);
        await GravarAsync(primeiro, conta);
        await GravarAsync(segundo, conta);
        await ConferirListaAsync(conta, 4, anterior ? 6 : 5);
    }

    private async Task<(Guid Processo, Guid Versao)> PublicarAsync(bool anterior)
    {
        ProcessoSeletivo processo = ProcessosDeInscricaoDeTeste.NovoProcessoDeInscricao(Guid.NewGuid().ToString());
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        (_, DadosEdital dados) = await PublicacaoDoProcessoDeTeste.PublicarEDivulgarAsync(contexto, processo);
        ProcessoSeletivoRepository repositorio = ProcessoSeletivoRepositoryDeTeste.Criar(contexto);
        VersaoConfiguracao versao = (await repositorio.ObterVersaoAtualAsync(processo.Id))!;
        if (anterior)
        {
            await PublicacaoDoProcessoDeTeste.PublicarRetificacaoAsync(contexto, processo.Id, processo, dados);
        }
        return (processo.Id, versao.Id);
    }

    private static Inscricao NovaInscricaoDaLista((Guid Processo, Guid Versao) processo, string conta) =>
        CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.FernandaDrumond, processo.Processo, conta, versaoFormulario: processo.Versao);

    private async Task GravarAsync((Guid Processo, Guid Versao) processo, string conta) =>
        await new CenarioDaInscricaoGravada(fixture).GravarAsync(NovaInscricaoDaLista(processo, conta));

    private async Task GravarCanceladaAsync((Guid Processo, Guid Versao) processo, string conta)
    {
        Inscricao inscricao = NovaInscricaoDaLista(processo, conta);
        string numero = BitConverter.ToUInt64(Guid.NewGuid().ToByteArray()).ToString(System.Globalization.CultureInfo.InvariantCulture);
        await new CenarioDaInscricaoGravada(fixture).GravarCanceladaAsync(inscricao, numero,
            new DateTimeOffset(2026, 1, 20, 0, 0, 0, TimeSpan.Zero),
            new ConteudoDoEnvio { Instante = new DateTimeOffset(2026, 1, 15, 0, 0, 0, TimeSpan.Zero) });
    }

    private async Task ConferirListaAsync(string conta, int quantidade, int comandos)
    {
        ApoioDaPersistenciaDoProcessoSeletivo.CapturadorDeSql contador = new();
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        await using MonolitoDbContext contexto = new CenarioDaInscricaoGravada(fixture).CriarDbContext(contador);
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.Cpf.Returns(PersonasDeTeste.FernandaDrumond.Valor);
        usuario.UserId.Returns(conta);
        Result<IReadOnlyList<MinhaInscricaoDto>> resultado = await MinhasInscricoesQueryHandler.Handle(new MinhasInscricoesQuery(),
            RepositoriosDaInscricaoDeTeste.Consultas(contexto, fixture, cifra), RepositoriosDaInscricaoDeTeste.Comprovantes(contexto, fixture, cifra),
            Processos(contexto), usuario, CancellationToken.None);
        resultado.Value.Should().HaveCount(quantidade);
        contador.Comandos.Should().HaveCount(comandos);
        await cifra.DidNotReceiveWithAnyArgs().DecryptAsync(default!, default!, default);
    }

    private static ProcessosDasInscricoes Processos(UniPlusDbContext contexto)
    {
        ProcessoSeletivoRepository processos = ProcessoSeletivoRepositoryDeTeste.Criar(contexto);
        IRegistroCodecsEnvelope registro = CenarioDeInscricaoPublicada.RegistroCodecs;
        return new ProcessosDasInscricoes(new CertameDivulgadoRepository(contexto), processos, registro,
            new PeriodoDaInscricaoResolver(processos, registro, CenarioDeInscricaoPublicada.Fuso()),
            new ContextoDaVersaoFixadaResolver(processos, registro), CenarioDeInscricaoPublicada.DentroDoPeriodo,
            NullLogger<ProcessosDasInscricoes>.Instance);
    }

}
