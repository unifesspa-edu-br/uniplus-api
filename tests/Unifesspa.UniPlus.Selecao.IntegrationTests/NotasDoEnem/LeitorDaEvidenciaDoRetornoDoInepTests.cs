namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Security.Cryptography;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.LotesDoEnemDeTeste;

[Trait("Category", "Integration")]
public sealed class LeitorDaEvidenciaDoRetornoDoInepTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    private static readonly DateTimeOffset Fim = ApoioDaEvidenciaDoInepDeTeste.Encerramento;

    [Fact]
    public async Task LerAsync_PeriodoAindaAberto_InformaInscricoesAbertasMesmoSemEdicao()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[0], edicao: null);
        ApoioDaEvidenciaDoInepDeTeste apoio = new(fixture, escopo);
        IReadOnlyList<EvidenciasDaInscricaoDoInep> resultado = await apoio.LerAsync(Fim, [Edicao]);
        resultado.Single().Evidencias.Should().Equal(EvidenciaDoRetornoDoInep.InscricoesAindaAbertas(2025));
    }

    [Fact]
    public async Task LerAsync_SemEnvio_ConsultaAindaNaoGeradaMesmoParaEdicaoNaoIndicada()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[0], edicao: null);
        ApoioDaEvidenciaDoInepDeTeste apoio = new(fixture, escopo);
        IReadOnlyList<EvidenciasDaInscricaoDoInep> resultado = await apoio.LerAsync(Fim.AddDays(1), [Edicao]);
        resultado.Single().Evidencias.Should().Equal(EvidenciaDoRetornoDoInep.ConsultaAindaNaoGerada(2025));
    }

    [Fact]
    public async Task LerAsync_EnvioAnteriorAoEncerramento_ConsultaAindaNaoGeradaMesmoParaEdicaoNaoIndicada()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid indicada = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[0]);
        await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[1], edicao: null);
        ApoioDaEvidenciaDoInepDeTeste apoio = new(fixture, escopo);
        await apoio.EnviarAsync(Fim, indicada);
        IReadOnlyList<EvidenciasDaInscricaoDoInep> resultado = await apoio.LerAsync(Fim.AddDays(1), [Edicao]);
        resultado.Should().HaveCount(2);
        resultado.SelectMany(r => r.Evidencias).Should().HaveCount(2).And.OnlyContain(e => e == EvidenciaDoRetornoDoInep.ConsultaAindaNaoGerada(2025));
    }

    [Fact]
    public async Task LerAsync_EnvioValido_DistingueEdicaoNaoIndicadaEInscricaoForaDoEnvio()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid enviada = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[0]);
        Guid fora = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[1]);
        Guid naoIndicada = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[2], edicao: null);
        ApoioDaEvidenciaDoInepDeTeste apoio = new(fixture, escopo);
        await apoio.EnviarAsync(Fim.AddDays(1), enviada);
        IReadOnlyList<EvidenciasDaInscricaoDoInep> resultado = await apoio.LerAsync(Fim.AddDays(2), [Edicao]);
        resultado.Single(r => r.InscricaoId == fora).Evidencias.Should().Equal(EvidenciaDoRetornoDoInep.InscricaoForaDoUltimoEnvio(2025));
        resultado.Single(r => r.InscricaoId == naoIndicada).Evidencias.Should().Equal(EvidenciaDoRetornoDoInep.EdicaoNaoIndicada(2025));
    }

    [Fact]
    public async Task LerAsync_ConsultaConcluida_DistingueResultadoAusenciaEConflito()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid comResultado = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[0]);
        Guid semResultado = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[1]);
        Guid conflito = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[2]);
        ApoioDaEvidenciaDoInepDeTeste apoio = new(fixture, escopo);
        GeracaoDeEnvioAoInep envio = await apoio.EnviarAsync(Fim.AddDays(1), comResultado, semResultado, conflito);
        LoteDeNotasDoEnem importacao = NovoLote(escopo, ResultadoComNotaEConflito(comResultado, conflito), Hash, Fim.AddDays(2));
        await SalvarAsync(fixture, importacao);
        await apoio.ReceberAsync(envio, 1, importacao);
        IReadOnlyList<EvidenciasDaInscricaoDoInep> resultado = await apoio.LerAsync(Fim.AddDays(3), [Edicao]);
        resultado.Single(r => r.InscricaoId == comResultado).Evidencias.Should().Equal(EvidenciaDoRetornoDoInep.ComResultado(2025));
        resultado.Single(r => r.InscricaoId == semResultado).Evidencias.Should().Equal(EvidenciaDoRetornoDoInep.SemResultado(2025));
        resultado.Single(r => r.InscricaoId == conflito).Evidencias.Should().Equal(EvidenciaDoRetornoDoInep.ConflitoPendente(2025));
        await ConferirLeituraDeCadaInscricaoAsync(apoio, resultado);
    }

    private static async Task ConferirLeituraDeCadaInscricaoAsync(ApoioDaEvidenciaDoInepDeTeste apoio, IReadOnlyList<EvidenciasDaInscricaoDoInep> doProcesso)
    {
        foreach (EvidenciasDaInscricaoDoInep esperada in doProcesso)
        {
            IReadOnlyList<EvidenciasDaInscricaoDoInep> sozinha = await apoio.LerAsync(Fim.AddDays(3), [Edicao], [esperada.InscricaoId]);
            sozinha.Should().ContainSingle().Which.Evidencias.Should().Equal(esperada.Evidencias);
        }
    }

    [Fact]
    public async Task LerAsync_UmaDasDuasPartesRecebida_InformaConsultaIncompleta()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid inscricao = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[0]);
        ApoioDaEvidenciaDoInepDeTeste apoio = new(fixture, escopo);
        Guid[] inscricoes = await apoio.AcrescentarInscricoesAsync(inscricao);
        GeracaoDeEnvioAoInep envio = await apoio.EnviarAsync(Fim.AddDays(1), inscricoes);
        LoteDeNotasDoEnem importacao = NovoLote(escopo, ComNota((inscricao, "240000000001", 600m)), Hash, Fim.AddDays(2));
        await SalvarAsync(fixture, importacao);
        await apoio.ReceberAsync(envio, 1, importacao);
        IReadOnlyList<EvidenciasDaInscricaoDoInep> resultado = await apoio.LerAsync(Fim.AddDays(3), [Edicao], [inscricao]);
        resultado.Single().Evidencias.Should().Equal(EvidenciaDoRetornoDoInep.ConsultaIncompleta(2025, 1, 2));
    }

    [Fact]
    public async Task LerAsync_MesmaImportacaoRecebidaEmOutraParte_NaoReativaResultadoAnterior()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid inscricao = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[0]);
        ApoioDaEvidenciaDoInepDeTeste apoio = new(fixture, escopo);
        Guid[] inscricoes = await apoio.AcrescentarInscricoesAsync(inscricao);
        GeracaoDeEnvioAoInep envio = await apoio.EnviarAsync(Fim.AddDays(1), inscricoes);
        LoteDeNotasDoEnem anterior = NovoLote(escopo, ComNota((inscricao, "240000000001", 600m)), Hash, Fim.AddDays(2));
        LoteDeNotasDoEnem posterior = NovoLote(
            escopo, new([], [], [new ConflitoDeLinhas(inscricao, LotesDoEnemDeTeste.LinhasEmConflito(1, 2))]), new string('b', 64), Fim.AddDays(3));
        await SalvarAsync(fixture, anterior, posterior);
        await apoio.ReceberAsync(envio, 1, anterior);
        await apoio.ReceberAsync(envio, 1, posterior);
        await apoio.ReceberAsync(envio, 2, anterior);
        IReadOnlyList<EvidenciasDaInscricaoDoInep> resultado = await apoio.LerAsync(Fim.AddDays(4), [Edicao], [inscricao]);
        resultado.Single().Evidencias.Should().Equal(EvidenciaDoRetornoDoInep.ConflitoPendente(2025));
    }

    [Fact]
    public async Task LerAsync_ResultadoDeEnvioAnterior_NaoContaNoUltimoEnvio()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid inscricao = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[0]);
        ApoioDaEvidenciaDoInepDeTeste apoio = new(fixture, escopo);
        GeracaoDeEnvioAoInep anterior = await apoio.EnviarAsync(Fim.AddDays(1), inscricao);
        LoteDeNotasDoEnem primeiro = NovoLote(escopo, ComNota((inscricao, "240000000001", 600m)), Hash, Fim.AddDays(2));
        await SalvarAsync(fixture, primeiro);
        await apoio.ReceberAsync(anterior, 1, primeiro);
        GeracaoDeEnvioAoInep ultimo = await apoio.EnviarAsync(Fim.AddDays(3), inscricao);
        LoteDeNotasDoEnem segundo = NovoLote(escopo, new([], [new LinhaSemInscritoNoCruzamento(1, "***.***.***-**", "Pessoa fictícia", null)], []), new string('b', 64), Fim.AddDays(4));
        await SalvarAsync(fixture, segundo);
        await apoio.ReceberAsync(ultimo, 1, segundo);
        IReadOnlyList<EvidenciasDaInscricaoDoInep> resultado = await apoio.LerAsync(Fim.AddDays(5), [Edicao]);
        resultado.Single().Evidencias.Should().Equal(EvidenciaDoRetornoDoInep.SemResultado(2025));
    }

    [Fact]
    public async Task LerAsync_ProvaAusenteNaLinha_RetornaComResultado()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid inscricao = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[0]);
        ApoioDaEvidenciaDoInepDeTeste apoio = new(fixture, escopo);
        GeracaoDeEnvioAoInep envio = await apoio.EnviarAsync(Fim.AddDays(1), inscricao);
        LoteDeNotasDoEnem importacao = NovoLote(escopo, new([new InscritoComNota(inscricao, "240000000001", Areas(0m, SituacaoDaProvaNoEnem.Ausente))], [], []), Hash, Fim.AddDays(2));
        await SalvarAsync(fixture, importacao);
        await apoio.ReceberAsync(envio, 1, importacao);
        IReadOnlyList<EvidenciasDaInscricaoDoInep> resultado = await apoio.LerAsync(Fim.AddDays(3), [Edicao]);
        resultado.Single().Evidencias.Should().Equal(EvidenciaDoRetornoDoInep.ComResultado(2025));
    }

    [Fact]
    public async Task LerAsync_FiltroDuasEdicoesERascunho_RetornaApenasEnviadasNaOrdemPorId()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid primeira = Guid.Parse("00000001-0000-0000-0000-ffffffffffff");
        Guid segunda = Guid.Parse("00000002-0000-0000-0000-000000000000");
        await CriarInscricoesComIdsAsync(escopo, primeira, segunda);
        Guid rascunho = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[2], SituacaoInscricao.Rascunho);
        await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[3]);
        ApoioDaEvidenciaDoInepDeTeste apoio = new(fixture, escopo);
        IReadOnlyList<EvidenciasDaInscricaoDoInep> resultado = await apoio.LerAsync(Fim.AddDays(1), [Edicao, "2024"], [segunda, rascunho, primeira]);
        resultado.Select(r => r.InscricaoId).Should().Equal(primeira, segunda);
        resultado.Should().OnlyContain(r => r.Evidencias.Select(e => e.EdicaoDoExame).SequenceEqual(new[] { 2025, 2024 }));
    }
    private static ResultadoDoCruzamento ResultadoComNotaEConflito(Guid comResultado, Guid conflito) =>
        new([new InscritoComNota(comResultado, "240000000001", Areas())], [],
            [new ConflitoDeLinhas(conflito, LotesDoEnemDeTeste.LinhasEmConflito(2, 3))]);

    private async Task CriarInscricoesComIdsAsync(Escopo escopo, params Guid[] ids)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        foreach (Guid id in ids)
        {
            contexto.Inscricoes.Add(InscricaoEnviada(id, escopo));
        }
        await contexto.SaveChangesAsync();
    }
    private static InscricaoRecord InscricaoEnviada(Guid id, Escopo escopo) => new()
    {
        Id = id,
        ProcessoSeletivoId = escopo.ProcessoId,
        CpfIndice = SHA256.HashData(id.ToByteArray()),
        ContaId = $"conta-{id:N}",
        EmissorToken = "https://issuer",
        Situacao = SituacaoInscricao.Enviada,
        VersaoFormularioId = Guid.CreateVersion7(),
        NumeroInscricao = $"UNI-{id.ToString("N")[..16]}",
        Revisao = 1,
        CreatedAt = Fim
    };

}
