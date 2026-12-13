namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDeInscricaoPublicada;
using static ProcessosDeInscricaoDeTeste;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class PrazoDaListaDeEsperaTests(InscricaoDbFixture fixture)
{
    private static readonly TimeProvider DepoisDoPrazo = new RelogioFixo(new DateTimeOffset(2026, 2, 2, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task SalvarEEnviar_DepoisDoPrazo_RecusamPeloPeriodo()
    {
        (Guid id, string etag, InscricaoRequest pedido) = await PrepararAsync();
        await using UniPlusDbContext db = fixture.CreateDbContext();
        CenarioDeInscricaoPublicada encerrada = new(fixture, DepoisDoPrazo);
        IUserContext usuario = UsuarioComCpf(PersonasDeTeste.FernandaDrumond);

        Result<PedidoDoRascunho> salvar = await Rascunho(db, usuario).PedidoAsync(id, pedido, usuario, CancellationToken.None);
        Result<ReciboDaInscricaoDto> enviar = await encerrada.EnviarAsync(db, id, pedido, etag, "00000915");

        salvar.Errors.Should().Contain(e => e.Error.Code == InscricaoErrorCodes.ForaDoPeriodo);
        enviar.Errors.Should().Contain(e => e.Error.Code == InscricaoErrorCodes.ForaDoPeriodo);
    }

    private async Task<(Guid Id, string ETag, InscricaoRequest Pedido)> PrepararAsync()
    {
        ProcessoSeletivo processo = NovoProcessoDeInscricao("Processo fictício com prazo encerrado");
        processo.DefinirOpcoesDeCurso(new(1, true)).IsSuccess.Should().BeTrue();
        CenarioDeInscricaoPublicada aberta = new(fixture);
        await using UniPlusDbContext db = aberta.CriarDbContext();
        (Guid id, InscricaoDto inicial) = await aberta.PublicarEIniciarAsync(db, processo, PersonasDeTeste.FernandaDrumond);
        Guid oferta = processo.DistribuicaoVagas.Single().OfertaCursoOrigemId;
        InscricaoRequest pedido = PedidoDeEnvio(processo, new Dictionary<string, JsonElement>()) with { OfertaCursoListaDeEsperaId = oferta };
        return (id, inicial.ETag, pedido);
    }

    private RascunhoDoCandidato Rascunho(UniPlusDbContext db, IUserContext usuario)
    {
        IProcessoSeletivoRepository processos = ProcessoSeletivoRepositoryDeTeste.Criar(db);
        IResolvedorFusoInstitucional fuso = Fuso();
        InscricaoDoDono dono = new(RepositoriosDaInscricaoDeTeste.Consultas(db, fixture), usuario);
        return new RascunhoDoCandidato(new InscricaoAtivaDoCandidato(dono), new PeriodoDaInscricaoResolver(processos, RegistroCodecs, fuso),
            new VersaoDaInscricaoResolver(processos, RegistroCodecs), new ContextoDaVersaoFixadaResolver(processos, RegistroCodecs),
            fuso, DepoisDoPrazo, CenarioDeInscricaoPublicada.CorrecoesSemPendencia());
    }
}
