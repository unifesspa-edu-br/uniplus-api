namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Text;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.LotesDoEnemDeTeste;

/// <summary>
/// Prova, contra Postgres real, as garantias que o domínio sozinho não dá sobre as notas do ENEM:
/// as restrições do banco, a seleção das inscrições da edição, a vigência do lote mais recente e a
/// regra de que quem trocou de edição deixa de ter nota vigente.
/// </summary>
[Trait("Category", "Integration")]
public sealed class NotasDoEnemPersistenceTests : IClassFixture<InscricaoDbFixture>
{
    private static readonly PersonasDeTeste.PessoaFicticia Fernanda = PersonasDeTeste.Candidatas[0];
    private static readonly PersonasDeTeste.PessoaFicticia Kevin = PersonasDeTeste.Candidatas[1];
    private static readonly PersonasDeTeste.PessoaFicticia Helena = PersonasDeTeste.Candidatas[2];
    private static readonly decimal Dizima = 301m / 3m;

    private readonly InscricaoDbFixture _fixture;

    public NotasDoEnemPersistenceTests(InscricaoDbFixture fixture) => _fixture = fixture;

    private sealed record LoteComAvaliacoes(Escopo Escopo, LoteDeNotasDoEnem Lote, Guid Fernanda, Guid Kevin, Guid Oferta);

    [Fact]
    public async Task Lote_MesmoArquivoEmOutraVersao_BancoRecusaNoMesmoEscopo()
    {
        Escopo escopo = await NovoEscopoAsync(_fixture);
        Guid outraVersao = await CriarVersaoSeguinteAsync(escopo.VersaoId);
        await SalvarAsync(_fixture, LoteVazio(escopo, Edicao));
        Func<Task> salvar = () => SalvarAsync(_fixture, LoteVazio(escopo with { VersaoId = outraVersao }, Edicao));

        (await salvar.Should().ThrowAsync<DbUpdateException>()).Which.InnerException.Should().BeOfType<PostgresException>()
            .Which.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
    }

    [Fact]
    public async Task Lote_MesmoArquivoEmOutraEdicaoOuEtapa_BancoAceita()
    {
        Escopo escopo = await NovoEscopoAsync(_fixture);
        await SalvarAsync(_fixture, LoteVazio(escopo, Edicao));

        await SalvarAsync(_fixture, LoteVazio(escopo, "2024"), LoteVazio(escopo with { EtapaId = Guid.CreateVersion7() }, Edicao));
    }

    private async Task<Guid> CriarVersaoSeguinteAsync(Guid versaoId)
    {
        await using UniPlusDbContext contexto = _fixture.CreateDbContext();
        VersaoConfiguracao anterior = await contexto.VersoesConfiguracao.SingleAsync(v => v.Id == versaoId);
        DocumentoCongelado documento = new(Encoding.UTF8.GetBytes("{}"), "1", "sha256@v1", Hash);
        VersaoConfiguracao seguinte = VersaoConfiguracao.Suceder(anterior, documento, Guid.CreateVersion7(), "conta-admin", DateTimeOffset.UtcNow);
        contexto.VersoesConfiguracao.Add(seguinte);
        await contexto.SaveChangesAsync();
        return seguinte.Id;
    }

    private static LoteDeNotasDoEnem LoteVazio(Escopo escopo, string edicao) =>
        LoteDeNotasDoEnem.Registrar(new(escopo.ProcessoId, escopo.EtapaId, edicao),
            new("INEP_ENEM_RETORNO", "v1", Hash, Hash), new("conta-admin", null, DateTimeOffset.UtcNow),
            0, escopo.VersaoId, ComNota(), new([], []));

    [Fact(DisplayName = "o banco recusa nota fora de 0 a 1000, lançamento repetido, etapa divergente do lote e inscrito fora do lote")]
    public async Task Constraints_RecusamLancamentosIncoerentes()
    {
        Escopo escopo = await NovoEscopoAsync(_fixture);
        Guid dentro = await InscreverAsync(_fixture, escopo, Fernanda);
        Guid fora = await InscreverAsync(_fixture, escopo, Kevin);
        Guid semLancamento = await InscreverAsync(_fixture, escopo, Helena);
        LoteDeNotasDoEnem lote = NovoLote(escopo, ComNota((dentro, "240000000001", 600m)), Hash, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        await SalvarAsync(_fixture, lote);
        await ExecutarAsync(InsereInscritoSemLancamento(lote.Id, semLancamento));

        await Recusa(InsereLancamento(lote.Id, dentro, escopo.EtapaId, "1000.001"), PostgresErrorCodes.CheckViolation);
        await Recusa(InsereLancamento(lote.Id, dentro, escopo.EtapaId, "-0.001"), PostgresErrorCodes.CheckViolation);
        await Recusa(InsereLancamento(lote.Id, dentro, escopo.EtapaId, "500"), PostgresErrorCodes.UniqueViolation);
        await Recusa(InsereLancamento(lote.Id, semLancamento, Guid.CreateVersion7(), "500"), PostgresErrorCodes.ForeignKeyViolation);
        await Recusa(InsereLancamento(lote.Id, fora, escopo.EtapaId, "500"), PostgresErrorCodes.ForeignKeyViolation);
    }

    [Fact(DisplayName = "as avaliações do lote são gravadas com a nota exata e a versão")]
    public async Task Avaliacoes_GravamComANotaExataEAVersao()
    {
        LoteComAvaliacoes cenario = await GravarLoteComAvaliacoesAsync();

        await using UniPlusDbContext leitura = _fixture.CreateDbContext();
        LoteDeNotasDoEnem gravado = await leitura.LotesDeNotasDoEnem.Include(l => l.Avaliacoes).SingleAsync(l => l.Id == cenario.Lote.Id);
        leitura.Entry(gravado).Property<int?>("TotalDeInscritosSemLinha").CurrentValue.Should().BeNull();
        gravado.VersaoConfiguracaoId.Should().Be(cenario.Escopo.VersaoId);
        gravado.Avaliacoes.Single(a => a.InscricaoId == cenario.Fernanda).Nota.Should().Be(Dizima);
        gravado.Avaliacoes.Single(a => a.InscricaoId == cenario.Kevin).Nota.Should().BeNull();
    }

    [Fact(DisplayName = "o banco recusa avaliação com nota sem situação apurada, repetida ou de etapa divergente do lote")]
    public async Task Avaliacoes_BancoRecusaIncoerencia()
    {
        LoteComAvaliacoes cenario = await GravarLoteComAvaliacoesAsync();
        Guid etapa = cenario.Escopo.EtapaId;
        Guid outraOferta = Guid.CreateVersion7();

        await Recusa(InsereAvaliacao(cenario, etapa, outraOferta, "INSCRITO_SEM_LINHA", "500"), PostgresErrorCodes.CheckViolation);
        await Recusa(InsereAvaliacao(cenario, etapa, outraOferta, "APURADA", "NULL"), PostgresErrorCodes.CheckViolation);
        await Recusa(InsereAvaliacao(cenario, etapa, outraOferta, "APURADA", "1000.001", "10000.01", "10"), PostgresErrorCodes.CheckViolation, "ck_avaliacoes_da_etapa_nota");
        await Recusa(InsereAvaliacao(cenario, etapa, outraOferta, "invalida", "NULL"), PostgresErrorCodes.CheckViolation);
        await Recusa(InsereAvaliacao(cenario, etapa, cenario.Oferta, "INSCRITO_SEM_LINHA", "NULL"), PostgresErrorCodes.UniqueViolation);
        await Recusa(InsereAvaliacao(cenario, Guid.CreateVersion7(), outraOferta, "INSCRITO_SEM_LINHA", "NULL"), PostgresErrorCodes.ForeignKeyViolation);
        await ExecutarAsync(InsereAvaliacao(cenario, etapa, outraOferta, "APURADA", "1000"));
    }

    [Fact]
    public async Task Avaliacoes_NotaAcimaDoLimiteComSomasValidas_BancoRecusa()
    {
        LoteComAvaliacoes cenario = await GravarLoteComAvaliacoesAsync();
        await Recusa(InsereAvaliacao(cenario, cenario.Escopo.EtapaId, Guid.CreateVersion7(), "APURADA", "1000.001", "10000", "10"),
            PostgresErrorCodes.CheckViolation, "ck_avaliacoes_da_etapa_nota");
    }

    [Theory]
    [InlineData("500", "NULL", "NULL")]
    [InlineData("NULL", "5000", "10")]
    [InlineData("500", "NULL", "10")]
    [InlineData("500", "5000", "NULL")]
    [InlineData("NULL", "5000", "NULL")]
    [InlineData("NULL", "NULL", "10")]
    [InlineData("500", "0", "0")]
    [InlineData("500", "-1", "10")]
    [InlineData("500", "10001", "10")]
    public async Task Avaliacoes_SomasIncoerentes_BancoRecusa(string nota, string soma, string pesos)
    {
        LoteComAvaliacoes cenario = await GravarLoteComAvaliacoesAsync();
        string situacao = nota == "NULL" ? "INSCRITO_SEM_LINHA" : "APURADA";
        string sql = InsereAvaliacao(cenario, cenario.Escopo.EtapaId, Guid.CreateVersion7(), situacao, nota, soma, pesos);

        Func<Task> executar = () => ExecutarAsync(sql);
        PostgresException erro = (await executar.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        erro.ConstraintName.Should().Be("ck_avaliacoes_da_etapa_somas");
    }

    [Fact]
    public async Task Avaliacoes_SomasCoerentes_BancoAceita()
    {
        LoteComAvaliacoes cenario = await GravarLoteComAvaliacoesAsync();
        await ExecutarAsync(InsereAvaliacao(cenario, cenario.Escopo.EtapaId, Guid.CreateVersion7(), "APURADA", "500", "5000", "10"));
    }

    [Fact(DisplayName = "o banco recusa o lote de uma versão da configuração inexistente")]
    public async Task Lote_VersaoInexistente_BancoRecusa()
    {
        Escopo escopo = await NovoEscopoAsync(_fixture);
        LoteDeNotasDoEnem semVersao = NovoLote(escopo with { VersaoId = Guid.CreateVersion7() }, ComNota(), Hash, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

        Func<Task> salvar = () => SalvarAsync(_fixture, semVersao);

        await salvar.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact(DisplayName = "o banco recusa ocorrência cuja forma não bate com o tipo, inclusive com números de linhas nulos")]
    public async Task Constraints_RecusamOcorrenciaForaDeForma()
    {
        Escopo escopo = await NovoEscopoAsync(_fixture);
        string inscricao = $"'{await InscreverAsync(_fixture, escopo, Fernanda)}'";
        LoteDeNotasDoEnem lote = NovoLote(escopo, ComNota(), Hash, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        await SalvarAsync(_fixture, lote);

        await Recusa(InsereOcorrencia(lote.Id, "LINHA_SEM_INSCRITO", "NULL", "NULL"), PostgresErrorCodes.CheckViolation);
        await Recusa(InsereOcorrencia(lote.Id, "CONFLITO", inscricao, "NULL"), PostgresErrorCodes.CheckViolation);
        await Recusa(InsereOcorrencia(lote.Id, "CONFLITO", inscricao, "ARRAY[3]"), PostgresErrorCodes.CheckViolation);
        await Recusa(InsereOcorrencia(lote.Id, "INSCRITO_SEM_LINHA", inscricao, "ARRAY[3]"), PostgresErrorCodes.CheckViolation);
        await Recusa(InsereOcorrencia(lote.Id, "LINHA_SEM_INSCRITO", inscricao, "ARRAY[3]"), PostgresErrorCodes.CheckViolation);
        await ExecutarAsync(InsereOcorrencia(lote.Id, "LINHA_SEM_INSCRITO", "NULL", "ARRAY[7]"));
        await ExecutarAsync(InsereOcorrencia(lote.Id, "CONFLITO", inscricao, "ARRAY[3,4]"));
    }

    [Fact(DisplayName = "só entram as inscrições enviadas que escolheram a edição; rascunho, cancelada e outra edição ficam de fora")]
    public async Task InscritosDaEdicao_SomenteSubmetidasDaEdicao()
    {
        Escopo escopo = await NovoEscopoAsync(_fixture);
        Guid enviada = await InscreverAsync(_fixture, escopo, Fernanda);
        await InscreverAsync(_fixture, escopo, Kevin, SituacaoInscricao.Rascunho);
        await InscreverAsync(_fixture, escopo, Helena, SituacaoInscricao.Cancelada);
        await InscreverAsync(_fixture, escopo, PersonasDeTeste.Candidatas[3], edicao: "2024");
        await InscreverAsync(_fixture, escopo, PersonasDeTeste.Candidatas[4], edicao: null);

        await using UniPlusDbContext leitura = _fixture.CreateDbContext();
        InscritosDaEdicaoDoEnem leitor = new(leitura, RepositoriosDaInscricaoDeTeste.Valores(_fixture));
        IReadOnlyList<InscritoDaEdicao> inscritos = await leitor.ListarAsync(escopo.ProcessoId, Edicao);

        inscritos.Should().ContainSingle().Which.InscricaoId.Should().Be(enviada);
        inscritos[0].Indice.Should().Be(IndiceCegoDoCpf.De(await new CalculadorDoIndiceCegoDoCpf(_fixture.BlindIndex).ComputarAsync(Fernanda.Cpf)));
        await ConferirIdsECpfsAsync(leitor, escopo.ProcessoId, enviada);
    }

    private static async Task ConferirIdsECpfsAsync(InscritosDaEdicaoDoEnem leitor, Guid processoId, Guid inscricaoId)
    {
        (await leitor.ListarIdsDasInscricoesAsync(processoId, Edicao)).Should().Equal(inscricaoId);
        (await leitor.ListarCpfsDasInscricoesAsync([inscricaoId])).Should().Equal(Fernanda.Cpf);
    }

    [Fact(DisplayName = "o segundo lote atualiza só a inscrição presente")]
    public async Task Vigencia_SegundoLoteAtualizaSomenteQuemAparece()
    {
        Escopo escopo = await NovoEscopoAsync(_fixture);
        Guid fernanda = await InscreverAsync(_fixture, escopo, Fernanda);
        Guid kevin = await InscreverAsync(_fixture, escopo, Kevin);
        LoteDeNotasDoEnem primeiro = NovoLote(
            escopo, ComNota((fernanda, "240000000001", 500m), (kevin, "240000000002", 510m)), new string('b', 64), new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        LoteDeNotasDoEnem segundo = NovoLote(escopo, ComNota((fernanda, "240000000001", 700m)), new string('c', 64), new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero));
        await SalvarAsync(_fixture, primeiro, segundo);

        await using UniPlusDbContext leitura = _fixture.CreateDbContext();
        await ConferirOrdemDosLotesAsync(leitura, escopo, primeiro, segundo);
        (await new LancamentosDeNotaReader(leitura).ListarVigentesAsync(escopo.EtapaId, [fernanda, kevin])).Should().HaveCount(10)
            .And.OnlyContain(l => (l.LoteId == segundo.Id && l.InscricaoId == fernanda && l.Nota == 700m)
                || (l.LoteId == primeiro.Id && l.InscricaoId == kevin && l.Nota == 510m));
    }

    private async Task ConferirOrdemDosLotesAsync(UniPlusDbContext leitura, Escopo escopo,
        LoteDeNotasDoEnem primeiro, LoteDeNotasDoEnem segundo)
    {
        LoteDeNotasDoEnemRepository repositorio = new(leitura, RepositoriosDaInscricaoDeTeste.Valores(_fixture));
        (await repositorio.ListarAsync(escopo.ProcessoId, escopo.EtapaId, Edicao))[0].Id.Should().Be(segundo.Id);
        (await repositorio.ListarAsync(escopo.ProcessoId, escopo.EtapaId, Edicao)).Select(l => l.Id).Should().Equal(segundo.Id, primeiro.Id);
    }

    [Fact(DisplayName = "quem trocou de edição depois da importação deixa de ter nota vigente, e o leiaute do lote não interfere")]
    public async Task LeitorDeLancamentos_InscricaoQueMudouDeEdicao_SemNotaVigente()
    {
        Escopo escopo = await NovoEscopoAsync(_fixture);
        Guid fernanda = await InscreverAsync(_fixture, escopo, Fernanda);
        Guid kevin = await InscreverAsync(_fixture, escopo, Kevin);
        await SalvarAsync(_fixture, NovoLote(
            escopo, ComNota((fernanda, "240000000001", 500m), (kevin, "240000000002", 510m)), Hash, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), leiaute: "OUTRO_LEIAUTE"));

        await InscricoesDoEnemDeTeste.TrocarEdicaoAsync(_fixture, kevin, "2024");

        await using UniPlusDbContext leitura = _fixture.CreateDbContext();
        IReadOnlyList<LancamentoVigente> vigentes = await new LancamentosDeNotaReader(leitura).ListarVigentesAsync(escopo.EtapaId, [fernanda, kevin]);
        vigentes.Select(l => l.InscricaoId).Distinct().Should().Equal(fernanda);
    }

    [Fact(DisplayName = "quem faltou aparece com situação ausente, e o inscrito sem lançamento não aparece como nota zero")]
    public async Task LeitorDeLancamentos_AusenteAparece_SemLinhaNaoAparece()
    {
        Escopo escopo = await NovoEscopoAsync(_fixture);
        Guid fernanda = await InscreverAsync(_fixture, escopo, Fernanda);
        Guid kevin = await InscreverAsync(_fixture, escopo, Kevin);
        ResultadoDoCruzamento cruzamento = new(
            [new InscritoComNota(fernanda, "240000000001", Areas(0m, SituacaoDaProvaNoEnem.Ausente))], [], []);
        await SalvarAsync(_fixture, NovoLote(escopo, cruzamento, Hash, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)));

        await using UniPlusDbContext leitura = _fixture.CreateDbContext();
        IReadOnlyList<LancamentoVigente> vigentes = await new LancamentosDeNotaReader(leitura).ListarVigentesAsync(escopo.EtapaId, [fernanda, kevin]);

        vigentes.Should().HaveCount(5).And.OnlyContain(l => l.InscricaoId == fernanda && l.Situacao == SituacaoDaProvaNoEnem.Ausente);
    }

    private async Task<LoteComAvaliacoes> GravarLoteComAvaliacoesAsync()
    {
        Escopo escopo = await NovoEscopoAsync(_fixture);
        Guid oferta = Guid.CreateVersion7();
        Guid fernanda = await InscreverAsync(_fixture, escopo, Fernanda);
        Guid kevin = await InscreverAsync(_fixture, escopo, Kevin);
        LoteDeNotasDoEnem lote = NovoLote(
            escopo, new([new InscritoComNota(fernanda, "240000000001", Areas(600m))], [],
                [new ConflitoDeLinhas(kevin, LotesDoEnemDeTeste.LinhasEmConflito(2, 3))]),
            Hash, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            avaliacoes: AvaliacoesComNotaEConflito(fernanda, kevin, oferta));
        await SalvarAsync(_fixture, lote);
        return new LoteComAvaliacoes(escopo, lote, fernanda, kevin, oferta);
    }

    private static AvaliacaoApurada[] AvaliacoesComNotaEConflito(Guid fernanda, Guid kevin, Guid oferta) =>
    [
        new(fernanda, oferta, "TECNOLOGICA", SituacaoDaAvaliacao.Apurada, new MediaPonderada(Dizima, 1m)),
        new(kevin, oferta, "TECNOLOGICA", SituacaoDaAvaliacao.EmConflito, null),
    ];

    private static string InsereInscritoSemLancamento(Guid loteId, Guid inscricao) =>
        $"INSERT INTO selecao.inscritos_da_importacao (id, importacao_id, inscricao_id, numero_de_inscricao_no_enem) VALUES ('{Guid.CreateVersion7()}', '{loteId}', '{inscricao}', '240000000003')";

    private static string InsereLancamento(Guid loteId, Guid inscricao, Guid etapa, string nota) =>
        $"WITH lancamento AS (INSERT INTO selecao.lancamentos_de_nota (id, tipo_de_origem, inscricao_id, etapa_processo_id, item_codigo, nota, situacao) VALUES ('{Guid.CreateVersion7()}', 'IMPORTACAO', '{inscricao}', '{etapa}', 'MATEMATICA', {nota}, 'PRESENTE') RETURNING id, tipo_de_origem, inscricao_id, etapa_processo_id, item_codigo) INSERT INTO selecao.origens_importacao_nota (lancamento_id, tipo_de_origem, importacao_id, inscricao_id, etapa_processo_id, item_codigo) SELECT id, tipo_de_origem, '{loteId}', inscricao_id, etapa_processo_id, item_codigo FROM lancamento";

    private static string InsereAvaliacao(LoteComAvaliacoes cenario, Guid etapa, Guid oferta, string situacao, string nota,
        string? soma = null, string? pesos = null) =>
        $"INSERT INTO selecao.avaliacoes_da_etapa (id, importacao_id, etapa_processo_id, inscricao_id, oferta_curso_id, grupo_area_enem_codigo, situacao, nota, soma_ponderada, soma_dos_pesos) VALUES ('{Guid.CreateVersion7()}', '{cenario.Lote.Id}', '{etapa}', '{cenario.Kevin}', '{oferta}', 'TECNOLOGICA', '{situacao}', {nota}, {soma ?? (nota == "NULL" ? "NULL" : $"({nota} * 10)")}, {pesos ?? (nota == "NULL" ? "NULL" : "10")})";

    private static string InsereOcorrencia(Guid loteId, string tipo, string inscricaoId, string linhas) =>
        $"INSERT INTO selecao.ocorrencias_da_importacao (id, importacao_id, tipo, inscricao_id, numeros_das_linhas) VALUES ('{Guid.CreateVersion7()}', '{loteId}', '{tipo}', {inscricaoId}, {linhas})";

    private async Task ExecutarAsync(string sql)
    {
        await using UniPlusDbContext context = _fixture.CreateDbContext();
        await context.Database.ExecuteSqlRawAsync(sql);
    }

    private async Task Recusa(string sql, string estado, string? constraint = null)
    {
        Func<Task> executar = () => ExecutarAsync(sql);

        PostgresException erro = (await executar.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be(estado);
        if (constraint is not null)
        {
            erro.ConstraintName.Should().Be(constraint);
        }
    }
}
