namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class VersoesDasEliminacoesNaPublicacaoTests(CascadingFixture fixture)
{
    private static readonly DateTimeOffset Instante = new(2026, 11, 2, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Retificar_ComEliminacoesV1_PreservaAsReferencias()
    {
        await using CenarioDaRetificacaoAtomica cenario = await PublicarAsync(RegraCatalogoSeed.VersaoV1);
        (await cenario.RetificarAsync(await cenario.SemearDocumentoAsync())).IsSuccess.Should().BeTrue();
        List<VersaoConfiguracao> versoes = await EstadoDaRetificacaoNoBanco.VersoesAsync(cenario.Servicos, cenario.ProcessoId);
        versoes.Should().HaveCount(2);
        foreach (VersaoConfiguracao versao in versoes) ConferirEliminacoes(versao, RegraCatalogoSeed.VersaoV1);
    }

    [Fact]
    public async Task Publicar_ComEliminacoesV2_CongelaAsReferencias()
    {
        await using CenarioDaRetificacaoAtomica cenario = await PublicarAsync(RegraCatalogoSeed.VersaoV2);
        List<VersaoConfiguracao> versoes = await EstadoDaRetificacaoNoBanco.VersoesAsync(cenario.Servicos, cenario.ProcessoId);
        versoes.Should().ContainSingle();
        ConferirEliminacoes(versoes.Single(), RegraCatalogoSeed.VersaoV2);
    }

    private Task<CenarioDaRetificacaoAtomica> PublicarAsync(string versao) =>
        CenarioDaRetificacaoAtomica.PublicadoComOpcoesAsync(fixture, new OpcoesDoProcessoSeletivoPublicavel
        {
            Nome = $"Eliminações {versao} {Guid.NewGuid()}",
            ClassificacaoPeloEnem = true,
            ComBancaDeImportacaoDasNotas = true,
            ComDadosDaInscricao = true,
            OrdemDaFaseDeResultado = 2,
            InicioDaFaseDeResultado = Instante.AddDays(20),
            FimDasInscricoes = Instante.AddDays(21),
            FasesAdicionais = [FormularioDeTeste.FaseDeInscricao(1, Instante.AddDays(1), Instante.AddDays(10), comPublicacao: false)],
            Complementar = processo => Complementar(processo, versao),
        }, Instante);

    private static void Complementar(ProcessoSeletivo processo, string versao)
    {
        processo.DefinirItens([
            FormularioDeTeste.CampoDaEdicaoDoEnem(0),
            ExemploDeProcessoSeletivoProcessoRico.DadoDeOpcaoPelaEscolaPublica(),
        ]).IsSuccess.Should().BeTrue();
        processo.DefinirFada(false, null).IsSuccess.Should().BeTrue();
        processo.DefinirRegrasDerivacao([ExemploDeProcessoSeletivoProcessoRico.DerivacaoDoEgressoDeEscolaPublica()]).IsSuccess.Should().BeTrue();
        processo.DefinirReferenciaTemporalDados(ReferenciaTemporalDados.Criar(ReferenciaTipo.FimInscricao, null, null).Value!).IsSuccess.Should().BeTrue();
        DefinirEliminacoes(processo, versao);
    }

    private static void DefinirEliminacoes(ProcessoSeletivo processo, string versao)
    {
        ConfiguracaoClassificacao anterior = processo.Classificacao!;
        ConfiguracaoClassificacao classificacao = ConfiguracaoClassificacao.Criar(Declaracao(anterior, versao)).Value!;
        processo.DefinirClassificacao(classificacao).IsSuccess.Should().BeTrue();
    }

    private static DeclaracaoDaClassificacao Declaracao(ConfiguracaoClassificacao anterior, string versao) => new()
    {
        RegraCalculo = anterior.RegraCalculo,
        RegraArredondamento = anterior.RegraArredondamento,
        CasasArredondamento = anterior.CasasArredondamento,
        RegraOrdemAlocacao = anterior.RegraOrdemAlocacao,
        BaseadoEmEnem = anterior.BaseadoEmEnem,
        ResolucaoPesoAreaEnem = anterior.ResolucaoPesoAreaEnem,
        QuadroPesoAreaEnem = [.. anterior.QuadroPesoAreaEnem],
        EscalaNotaFinal = anterior.EscalaNotaFinal,
        RegrasEliminacao = Eliminacoes(versao),
    };

    private static RegraEliminacao[] Eliminacoes(string versao) =>
    [
        RegraEliminacao.Criar(Referencia("ELIMINACAO_CORTE_EM_AREA", versao), new ParametrosEliminacaoPorCorteEmAreaDoEnem("REDACAO", 400m)).Value!,
        RegraEliminacao.Criar(Referencia("ELIMINACAO_ZERO_EM_AREA", versao), new ParametrosEliminacaoPorZeroEmAreaDoEnem()).Value!,
    ];

    private static ReferenciaRegra Referencia(string codigo, string versao)
    {
        RegraCatalogoSeedItem item = RegraCatalogoSeed.Itens.Single(r => r.Codigo == codigo && r.Versao == versao);
        return ReferenciaRegra.De(item.Codigo, item.Versao, item.ComputarHash());
    }

    private static void ConferirEliminacoes(VersaoConfiguracao versao, string versaoDaRegra)
    {
        JsonArray regras = JsonNode.Parse(versao.ConfiguracaoCongelada)!["classificacao"]!["regrasEliminacao"]!.AsArray();
        regras.Should().HaveCount(2);
        foreach (string codigo in new[] { "ELIMINACAO_CORTE_EM_AREA", "ELIMINACAO_ZERO_EM_AREA" })
        {
            JsonNode referencia = regras.Single(r => r!["regra"]!["codigo"]!.GetValue<string>() == codigo)!["regra"]!;
            referencia["versao"]!.GetValue<string>().Should().Be(versaoDaRegra);
            referencia["hash"]!.GetValue<string>().Should().Be(Referencia(codigo, versaoDaRegra).Hash);
        }
    }
}
