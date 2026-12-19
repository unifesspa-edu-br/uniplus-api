namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Security.Cryptography;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.LotesDoEnemDeTeste;

[Trait("Category", "Integration")]
public sealed class LeitorDasEdicoesDoEnemTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact]
    public async Task ResumirAsync_EdicaoSemDados_DevolveResumoVazioNaOrdemPedida()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        IReadOnlyList<ResumoDaEdicaoDoEnem> resultado = await new LeitorDasEdicoesDoEnem(contexto).ResumirAsync(escopo.ProcessoId, escopo.EtapaId, ["2024", Edicao]);
        resultado.Should().Equal(new ResumoDaEdicaoDoEnem("2024", 0, null, 0, 0, 0), new ResumoDaEdicaoDoEnem(Edicao, 0, null, 0, 0, 0));
    }

    [Fact]
    public async Task ResumirAsync_EnviosERecebimentos_ContaSomenteUltimoEnvioELotesDistintos()
    {
        Cenario cenario = await PrepararCenarioAsync();
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        IReadOnlyList<ResumoDaEdicaoDoEnem> resultado = await new LeitorDasEdicoesDoEnem(contexto).ResumirAsync(cenario.Escopo.ProcessoId, cenario.Escopo.EtapaId, [Edicao, "2024"]);
        resultado[0].Should().Be(new ResumoDaEdicaoDoEnem(Edicao, 1001,
            new(cenario.Atual.Id, cenario.Atual.GeradoEm, 1001, 2), 2, 2, 0));
        resultado[1].Should().Be(new ResumoDaEdicaoDoEnem("2024", 0,
            new(cenario.OutraEdicao.Id, cenario.OutraEdicao.GeradoEm, 1, 1), 0, 0, 0));
    }

    [Fact]
    public async Task ResumirAsync_DuasEtapasNaMesmaEdicao_RetornaEnvioDaEtapa()
    {
        Escopo primeira = await NovoEscopoAsync(fixture);
        Escopo segunda = primeira with { EtapaId = Guid.CreateVersion7() };
        Guid inscricao = await InscreverAsync(fixture, primeira, PersonasDeTeste.Candidatas[0]);
        GeracaoDeEnvioAoInep primeiroEnvio = CriarEnvio(primeira, Edicao, [inscricao]);
        GeracaoDeEnvioAoInep segundoEnvio = CriarEnvio(segunda, Edicao, [inscricao]);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        contexto.GeracoesDeEnvioAoInep.Add(primeiroEnvio);
        await contexto.SaveChangesAsync();
        contexto.GeracoesDeEnvioAoInep.Add(segundoEnvio);
        await contexto.SaveChangesAsync();
        LeitorDasEdicoesDoEnem leitor = new(contexto);
        (await leitor.ResumirAsync(primeira.ProcessoId, primeira.EtapaId, [Edicao])).Single().UltimoEnvio!.Id.Should().Be(primeiroEnvio.Id);
        (await leitor.ResumirAsync(segunda.ProcessoId, segunda.EtapaId, [Edicao])).Single().UltimoEnvio!.Id.Should().Be(segundoEnvio.Id);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public async Task ResumirAsync_DecisoesDosCursos_ContaInscricaoEnquantoHouverCursoPendente(bool decidirSegundo, int esperado)
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid primeiroCurso = Guid.CreateVersion7();
        Guid segundoCurso = Guid.CreateVersion7();
        Guid inscricao = await InscricoesDoEnemDeTeste.NovaInscricaoAsync(fixture, new(escopo.ProcessoId,
            PersonasDeTeste.Candidatas[0], SituacaoInscricao.Enviada, Edicao)
        { OfertaCursoId = primeiroCurso, OfertaCursoSegundaOpcaoId = segundoCurso });
        LoteDeNotasDoEnem lote = NovoLote(escopo, new([], [], [new(inscricao, LinhasEmConflito(2, 3))]), Hash, DateTimeOffset.UnixEpoch);
        await SalvarAsync(fixture, lote);
        await RegistrarDecisoesAsync(escopo, lote, inscricao, primeiroCurso, segundoCurso, decidirSegundo);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        IReadOnlyList<ResumoDaEdicaoDoEnem> resultado = await new LeitorDasEdicoesDoEnem(contexto).ResumirAsync(escopo.ProcessoId, escopo.EtapaId, [Edicao, "2024"]);
        resultado[0].ConflitosPendentes.Should().Be(esperado);
        resultado[1].ConflitosPendentes.Should().Be(0);
    }

    [Fact]
    public async Task ResumirAsync_ConflitoDeLoteSubstituido_NaoContaPendente()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid inscricao = await InscricoesDoEnemDeTeste.NovaInscricaoAsync(fixture, new(escopo.ProcessoId,
            PersonasDeTeste.Candidatas[0], SituacaoInscricao.Enviada, Edicao)
        { OfertaCursoId = Guid.CreateVersion7() });
        LoteDeNotasDoEnem anterior = NovoLote(escopo, new([], [], [new(inscricao, LinhasEmConflito(2, 3))]), Hash, DateTimeOffset.UnixEpoch);
        LoteDeNotasDoEnem atual = NovoLote(escopo, ComNota((inscricao, "240000000001", 600m)), new string('b', 64), DateTimeOffset.UnixEpoch.AddDays(1));
        await SalvarAsync(fixture, anterior, atual);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        IReadOnlyList<ResumoDaEdicaoDoEnem> resultado = await new LeitorDasEdicoesDoEnem(contexto).ResumirAsync(escopo.ProcessoId, escopo.EtapaId, [Edicao]);
        resultado.Single().ConflitosPendentes.Should().Be(0);
    }

    [Fact]
    public async Task ResumirAsync_ConflitoEmOutraEdicao_ContaSomenteNaEdicaoDoConflito()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid inscricao = await InscricoesDoEnemDeTeste.NovaInscricaoAsync(fixture, new(escopo.ProcessoId,
            PersonasDeTeste.Candidatas[0], SituacaoInscricao.Enviada, Edicao)
        { OfertaCursoId = Guid.CreateVersion7() });
        LoteDeNotasDoEnem lote = NovoLote(escopo, new([], [], [new(inscricao, LinhasEmConflito(2, 3))]),
            Hash, DateTimeOffset.UnixEpoch, edicao: "2024");
        await SalvarAsync(fixture, lote);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        IReadOnlyList<ResumoDaEdicaoDoEnem> resultado = await new LeitorDasEdicoesDoEnem(contexto).ResumirAsync(escopo.ProcessoId, escopo.EtapaId, [Edicao, "2024"]);
        resultado.Select(item => item.ConflitosPendentes).Should().Equal(0, 1);
    }

    private async Task RegistrarDecisoesAsync(Escopo escopo, LoteDeNotasDoEnem lote, Guid inscricao,
        Guid primeiroCurso, Guid segundoCurso, bool decidirSegundo)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid ocorrencia = lote.Ocorrencias.Single().Id;
        LinhaDoConflitoDoRetorno linha = await contexto.Set<LinhaDoConflitoDoRetorno>().FirstAsync(l => l.OcorrenciaId == ocorrencia);
        Guid[] cursos = decidirSegundo ? [primeiroCurso, segundoCurso] : [primeiroCurso];
        foreach (Guid curso in cursos) RegistrarDecisao(contexto, escopo, linha, inscricao, curso);
        await contexto.SaveChangesAsync();
    }

    private static void RegistrarDecisao(UniPlusDbContext contexto, Escopo escopo, LinhaDoConflitoDoRetorno linha, Guid inscricao, Guid curso)
    {
        AvaliacaoDoConflito avaliacao = AvaliacaoDoConflito.Criar(linha.Id, linha.OcorrenciaId, new(inscricao, linha.NumeroDaLinha, curso, "GERAL", new(600m, 1m)));
        contexto.Add(avaliacao);
        contexto.Add(DecisaoDoConflitoDoInep.Registrar(avaliacao, escopo.VersaoId, Guid.CreateVersion7(),
            TextoSensivelCifrado.Reidratar([1, 2, 3]), new("conta-ficticia", null, DateTimeOffset.UnixEpoch), null).Value!);
    }

    private async Task<Cenario> PrepararCenarioAsync()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Escopo outro = await NovoEscopoAsync(fixture);
        Guid inscricao = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[0]);
        Guid outraInscricao = await InscreverAsync(fixture, outro, PersonasDeTeste.Candidatas[1]);
        Guid[] inscricoes = await CriarInscricoesAsync(inscricao);
        GeracaoDeEnvioAoInep antigo = CriarEnvio(escopo, Edicao, [inscricao]);
        GeracaoDeEnvioAoInep atual = CriarEnvio(escopo, Edicao, inscricoes);
        GeracaoDeEnvioAoInep outraEdicao = CriarEnvio(escopo, "2024", [inscricao]);
        GeracaoDeEnvioAoInep outroProcesso = CriarEnvio(outro, Edicao, [outraInscricao]);
        await GravarCenarioAsync(escopo, [antigo, atual, outraEdicao, outroProcesso]);
        return new Cenario(escopo, atual, outraEdicao);
    }

    private async Task GravarCenarioAsync(Escopo escopo, GeracaoDeEnvioAoInep[] envios)
    {
        LoteDeNotasDoEnem primeiro = CriarLote(escopo, Hash);
        LoteDeNotasDoEnem segundo = CriarLote(escopo, new string('b', 64));
        await SalvarAsync(fixture, primeiro, segundo);
        await GravarAsync(envios, primeiro.Id, segundo.Id);
    }

    private sealed record Cenario(Escopo Escopo, GeracaoDeEnvioAoInep Atual, GeracaoDeEnvioAoInep OutraEdicao);

    private async Task GravarAsync(GeracaoDeEnvioAoInep[] envios, Guid primeiro, Guid segundo)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        foreach (GeracaoDeEnvioAoInep envio in envios)
        {
            contexto.GeracoesDeEnvioAoInep.Add(envio);
            await contexto.SaveChangesAsync();
        }
        contexto.RecebimentosDePartesDoEnvio.AddRange(Receber(envios[0].Id, 1, primeiro), Receber(envios[1].Id, 1, primeiro),
            Receber(envios[1].Id, 2, primeiro), Receber(envios[1].Id, 1, segundo));
        await contexto.SaveChangesAsync();
    }

    private static GeracaoDeEnvioAoInep CriarEnvio(Escopo escopo, string edicao, Guid[] inscricoes)
    {
        var envio = GeracaoDeEnvioAoInep.Registrar(new(escopo.ProcessoId, escopo.EtapaId, edicao),
            escopo.Origem, "INEP_ENVIO", "v1", Hash, new("conta-ficticia", null, DateTimeOffset.UnixEpoch), inscricoes);
        return envio;
    }

    private async Task<Guid[]> CriarInscricoesAsync(Guid inscricao)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        InscricaoRecord modelo = await contexto.Inscricoes.SingleAsync(item => item.Id == inscricao);
        RespostaDaInscricaoRecord resposta = await contexto.RespostasDaInscricao.SingleAsync(resposta => resposta.InscricaoId == inscricao && resposta.ValorCodigo == Edicao);
        Guid[] ids = [.. Enumerable.Range(0, 1000).Select(_ => Guid.NewGuid())];
        foreach (Guid id in ids) AdicionarInscricao(contexto, modelo, resposta, id);
        await contexto.SaveChangesAsync();
        return [.. ids.Append(inscricao).Order()];
    }

    private static void AdicionarInscricao(UniPlusDbContext contexto, InscricaoRecord modelo, RespostaDaInscricaoRecord resposta, Guid id)
    {
        contexto.Inscricoes.Add(NovaInscricao(modelo, id));
        contexto.PreenchimentosDoFormulario.Add(NovoPreenchimento(modelo, id));
        contexto.RespostasDaInscricao.Add(NovaResposta(resposta, id));
    }

    private static InscricaoRecord NovaInscricao(InscricaoRecord modelo, Guid id) => new()
    {
        Id = id,
        ProcessoSeletivoId = modelo.ProcessoSeletivoId,
        CpfIndice = SHA256.HashData(id.ToByteArray()),
        ContaId = $"conta-{id:N}",
        EmissorToken = modelo.EmissorToken,
        Situacao = modelo.Situacao,
        VersaoFormularioId = modelo.VersaoFormularioId,
        NumeroInscricao = $"UNI-{id.ToString("N")[..16]}",
        Revisao = 1,
        CreatedAt = modelo.CreatedAt
    };

    private static PreenchimentoDoFormularioRecord NovoPreenchimento(InscricaoRecord modelo, Guid id) => new()
    {
        Id = id,
        InscricaoId = id,
        FormularioCodigo = "INSCRICAO",
        FaseChave = "INSCRICAO",
        VersaoConfiguracaoId = modelo.VersaoFormularioId,
        Motivo = MotivoDoPreenchimento.Formulario,
        Situacao = SituacaoDoPreenchimento.Rascunho,
        CreatedAt = modelo.CreatedAt
    };

    private static RespostaDaInscricaoRecord NovaResposta(RespostaDaInscricaoRecord resposta, Guid id) => new()
    {
        Id = Guid.NewGuid(),
        InscricaoId = id,
        PreenchimentoId = id,
        DadoCodigo = resposta.DadoCodigo,
        Origem = resposta.Origem,
        Tipo = resposta.Tipo,
        Posicao = resposta.Posicao,
        ValorCodigo = resposta.ValorCodigo
    };

    private static LoteDeNotasDoEnem CriarLote(Escopo escopo, string hash) => NovoLote(escopo,
        new ResultadoDoCruzamento([], [new LinhaSemInscritoNoCruzamento(1, "***.***.***-**", "Pessoa fictícia", null)], []),
        hash, DateTimeOffset.UnixEpoch);

    private static RecebimentoDeParteDoEnvio Receber(Guid envio, int parte, Guid lote) =>
        RecebimentoDeParteDoEnvio.Registrar(envio, parte, lote, new("conta-ficticia", null, DateTimeOffset.UnixEpoch));
}
