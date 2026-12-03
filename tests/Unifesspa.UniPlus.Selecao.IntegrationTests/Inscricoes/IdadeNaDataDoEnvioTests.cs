namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDeInscricaoPublicada;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessosDeInscricaoDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.PublicacaoDoProcessoDeTeste;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class IdadeNaDataDoEnvioTests(InscricaoDbFixture fixture)
{
    private readonly FakeTimeProvider _relogio = new(new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData("1966-01-16", 59)]
    [InlineData("1965-01-16", 60)]
    public async Task Correcao_ComOuSemMudancaDoNascimento_UsaDiaDoPrimeiroEnvio(string nascimentoCorrigido, int idadeCorrigida)
    {
        CenarioDeInscricaoPublicada cenario = new(fixture, _relogio);
        await using UniPlusDbContext db = cenario.CriarDbContext();
        ProcessoSeletivo processo = ProcessoComIdadeMinima(0);
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo);
        string etag = await cenario.IniciarComoFernandaAsync(db, processoId);
        await EnviarAsync(cenario, db, processo, processoId, etag, "1966-01-16");
        (Inscricao enviada, _) = await cenario.RelerAsync(processoId);
        ConferirIdade(enviada, 59);
        _relogio.Advance(TimeSpan.FromDays(1));
        await EnviarAsync(cenario, db, processo, processoId, enviada.ETag, nascimentoCorrigido);
        (Inscricao corrigida, _) = await cenario.RelerAsync(processoId);
        ConferirIdade(corrigida, idadeCorrigida);
        _relogio.Advance(TimeSpan.FromDays(1));
        await EnviarAsync(cenario, db, processo, processoId, corrigida.ETag, nascimentoCorrigido);
        (Inscricao corrigidaNovamente, _) = await cenario.RelerAsync(processoId);
        ConferirIdade(corrigidaNovamente, idadeCorrigida);
    }

    [Fact]
    public async Task InscricaoEnviada_SemDataGravada_NaoGravaIdadeNaCorrecao()
    {
        CenarioDeInscricaoPublicada cenario = new(fixture, _relogio);
        await using UniPlusDbContext db = cenario.CriarDbContext();
        ProcessoSeletivo processo = ProcessoComIdadeNaExibicao();
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo);
        string etag = await cenario.IniciarComoFernandaAsync(db, processoId);
        await EnviarAsync(cenario, db, processo, processoId, etag, "1966-01-16");
        (Inscricao enviada, _) = await cenario.RelerAsync(processoId);
        await ApagarDataAsync(db, enviada.Id);
        _relogio.Advance(TimeSpan.FromDays(1));
        await ConferirLeituraECorrecaoAsync(cenario, db, processo, processoId);
    }

    private static async Task ApagarDataAsync(UniPlusDbContext db, Guid inscricaoId)
    {
        int alteradas = await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE selecao.respostas_da_inscricao SET data_de_referencia = NULL WHERE inscricao_id = {inscricaoId} AND codigo_do_dado = 'IDADE_NA_DATA_DO_ENVIO'");
        alteradas.Should().Be(1);
        db.ChangeTracker.Clear();
    }

    private static async Task ConferirLeituraECorrecaoAsync(CenarioDeInscricaoPublicada cenario, UniPlusDbContext db, ProcessoSeletivo processo, Guid processoId)
    {
        Result<InscricaoDto> lido = await cenario.ObterAsync(db, processoId, UsuarioComCpf(PersonasDeTeste.FernandaDrumond));
        lido.IsSuccess.Should().BeTrue(lido.Error?.Message);
        lido.Value!.Formulario.DatasDeReferenciaDosDerivados.Should().BeEmpty();
        (Inscricao enviada, _) = await cenario.RelerAsync(processoId);
        await EnviarAsync(cenario, db, processo, processoId, enviada.ETag, "1965-01-16");
        (Inscricao corrigida, _) = await cenario.RelerAsync(processoId);
        corrigida.Formulario.Derivados.Should().NotContainKey("IDADE_NA_DATA_DO_ENVIO");
        corrigida.Formulario.DatasDeReferenciaDosDerivados.Should().BeEmpty();
    }

    private static ProcessoSeletivo ProcessoComIdadeNaExibicao()
    {
        DadoColetado campo = DadoColetadoDeTeste.Coletando("CONCORRER_PCD", 1)
            .NaSecao(FormularioDeTeste.Secao)
            .ExibidoQuando(ExibicaoDeTeste.Quando("IDADE_NA_DATA_DO_ENVIO", Operador.MaiorIgual, 60)).Construir();
        return NovoProcessoDeInscricao(nameof(InscricaoEnviada_SemDataGravada_NaoGravaIdadeNaCorrecao), camposAdicionais: [campo]);
    }

    [Fact]
    public async Task Get_RascunhoDepoisDoAniversario_AvaliaComODiaDaLeitura()
    {
        CenarioDeInscricaoPublicada cenario = new(fixture, _relogio);
        await using UniPlusDbContext db = cenario.CriarDbContext();
        ProcessoSeletivo processo = ProcessoComIdadeMinima();
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo);
        string etag = await cenario.IniciarComoFernandaAsync(db, processoId);
        await SalvarNascimentoAsync(cenario, db, processo, processoId, etag);
        _relogio.Advance(TimeSpan.FromDays(1));
        Result<InscricaoDto> lido = await cenario.ObterAsync(db, processoId, UsuarioComCpf(PersonasDeTeste.FernandaDrumond));
        lido.IsSuccess.Should().BeTrue(lido.Error?.Message);
        lido.Value!.Avaliacao.Modalidades.Situacao!.Codigo.Should().Be("CONCORRE");
        lido.Value.Formulario.DatasDeReferenciaDosDerivados.Should().BeEmpty();
    }

    private static async Task SalvarNascimentoAsync(CenarioDeInscricaoPublicada cenario, UniPlusDbContext db, ProcessoSeletivo processo, Guid id, string etag)
    {
        Dictionary<string, JsonElement> respostas = new(StringComparer.Ordinal) { ["DATA_NASCIMENTO"] = JsonSerializer.SerializeToElement("1966-01-16") };
        Result<InscricaoDto> salvo = await cenario.SalvarAsync(db, id, PedidoDeEnvio(processo, respostas), etag);
        salvo.IsSuccess.Should().BeTrue(salvo.Error?.Message);
    }

    private static ProcessoSeletivo ProcessoComIdadeMinima(int idade = 60)
    {
        CondicaoDnf condicao = CondicaoDnf.Criar("IDADE_NA_DATA_DO_ENVIO", Operador.MaiorIgual, JsonSerializer.SerializeToElement(idade)).Value!;
        PredicadoDnf regra = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, condicao)]).Value!;
        ModalidadeSelecionada ampla = ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla,
            ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with
        { RegraRemanejamento = null, RegraDeAplicabilidade = regra }, 40).Value!;
        return NovoProcessoDeInscricao(nameof(Get_RascunhoDepoisDoAniversario_AvaliaComODiaDaLeitura), modalidades: [ampla]);
    }

    private static async Task EnviarAsync(CenarioDeInscricaoPublicada cenario, UniPlusDbContext db, ProcessoSeletivo processo, Guid id, string etag, string nascimento)
    {
        Dictionary<string, JsonElement> respostas = new(StringComparer.Ordinal) { ["DATA_NASCIMENTO"] = JsonSerializer.SerializeToElement(nascimento) };
        Result<ReciboDaInscricaoDto> envio = await cenario.EnviarAsync(db, id, PedidoDeEnvio(processo, respostas), etag, "00000352");
        envio.IsSuccess.Should().BeTrue(envio.Error?.Message ?? string.Join("; ", envio.Errors.Select(static e => e.Error.Message)));
    }

    private static void ConferirIdade(Inscricao inscricao, int idade)
    {
        inscricao.Formulario.Derivados["IDADE_NA_DATA_DO_ENVIO"].GetInt32().Should().Be(idade);
        inscricao.Formulario.DatasDeReferenciaDosDerivados["IDADE_NA_DATA_DO_ENVIO"].Should().Be(new DateOnly(2026, 1, 15));
    }
}
