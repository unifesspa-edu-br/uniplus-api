namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.LotesDoEnemDeTeste;

[Trait("Category", "Integration")]
public sealed class LeitorDosConflitosDoRetornoDoInepTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact]
    public async Task ListarAsync_ConflitoSubstituidoPorOutraImportacao_RetornaSomenteConflitoVigente()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid anterior = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[0]);
        Guid vigente = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[1]);
        LoteDeNotasDoEnem primeiro = LoteComConflitos(escopo, anterior, vigente);
        LoteDeNotasDoEnem segundo = NovoLote(escopo, ComNota((anterior, "240000000001", 600m)), new string('b', 64), Instante.AddDays(1));
        await SalvarAsync(fixture, primeiro, segundo);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        IReadOnlyList<ConflitoDoRetornoDoInep> resultado = await new LeitorDosConflitosDoRetornoDoInep(contexto)
            .ListarAsync(escopo.ProcessoId, escopo.EtapaId, Edicao);
        resultado.Should().ContainSingle().Which.InscricaoId.Should().Be(vigente);
        resultado[0].Vigente.Should().BeTrue();
        ConferirAusenciaDeDadosPessoais(resultado, PersonasDeTeste.Candidatas[1]);
    }

    [Fact]
    public async Task ObterAsync_EdicaoDiferenteOuOcorrenciaSemConflito_RetornaNulo()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid inscricao = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[0]);
        LoteDeNotasDoEnem lote = NovoLote(escopo, new([],
            [new LinhaSemInscritoNoCruzamento(4, "***.***.***-**", Nome: null, Sexo: null)],
            [new ConflitoDeLinhas(inscricao, LinhasEmConflito(2, 3))]), Hash, Instante);
        await SalvarAsync(fixture, lote);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        LeitorDosConflitosDoRetornoDoInep leitor = new(contexto);
        Guid ocorrencia = lote.Ocorrencias.Single(o => o.InscricaoId == inscricao).Id;
        Guid semConflito = lote.Ocorrencias.Single(o => o.InscricaoId is null).Id;
        (await leitor.ObterAsync(escopo.ProcessoId, escopo.EtapaId, "2024", ocorrencia)).Should().BeNull();
        (await leitor.ObterAsync(escopo.ProcessoId, escopo.EtapaId, Edicao, semConflito)).Should().BeNull();
    }

    private static readonly DateTimeOffset Instante = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static LoteDeNotasDoEnem LoteComConflitos(Escopo escopo, params Guid[] inscricoes) =>
        NovoLote(escopo, new([], [], [.. inscricoes.Select(id => new ConflitoDeLinhas(id, LinhasEmConflito(2, 3)))]), Hash, Instante);

    private static void ConferirAusenciaDeDadosPessoais(IReadOnlyList<ConflitoDoRetornoDoInep> resultado, PersonasDeTeste.PessoaFicticia pessoa)
    {
        string resposta = JsonSerializer.Serialize(resultado);
        resposta.Should().NotContain(pessoa.Cpf);
        resposta.Should().NotContain(pessoa.Nome);
        resposta.Should().NotContain("Justificativa");
    }
}
