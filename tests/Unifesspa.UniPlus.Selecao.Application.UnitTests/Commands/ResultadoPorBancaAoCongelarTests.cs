namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ResultadoPorBancaAoCongelarTests
{
    [Fact]
    public async Task Publicacao_PreliminarPorBancaSemBancas_Recusa()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out _);
        AnaliseDocumentalDeTeste.Declarar(processo);
        MontagemDoResultadoPorBanca.DeclararSemDefinitivo(processo);
        Result resultado = await MontagemDoResultadoPorBanca.Publicar(processo);
        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Should().Contain(e => e.Field == "/cronograma/fases/0/publicacoesPrevistas/2/bancasQuePublicamChaves"
            && e.Error.Code == "Recurso.PreliminarPorBancaSemBancasQuePublicam");
    }

    [Fact]
    public async Task Publicacao_ConsolidadoSemBancas_NaoRecusaPelaRegra()
    {
        ProcessoSeletivo processo = MontagemDoResultadoPorBanca.Criar();
        AnaliseDocumentalDeTeste.Declarar(processo);
        MontagemDoResultadoPorBanca.Declarar(processo, "RESULTADO_PRELIMINAR_CONSOLIDADO", [], []);
        Result resultado = await MontagemDoResultadoPorBanca.Publicar(processo);
        MontagemDoResultadoPorBanca.SemRecusas(resultado);
    }

    [Fact]
    public async Task Publicacao_DefinitivoComBancasDiferentes_RecusaNoDefinitivo()
    {
        ProcessoSeletivo processo = MontagemDoResultadoPorBanca.Criar();
        AnaliseDocumentalDeTeste.Declarar(processo);
        MontagemDoResultadoPorBanca.Declarar(processo, "RESULTADO_POR_BANCA", ["primeira"], ["segunda"]);
        Result resultado = await MontagemDoResultadoPorBanca.Publicar(processo);
        resultado.Errors.Should().Contain(e => e.Field == "/cronograma/fases/0/publicacoesPrevistas/2/bancasQuePublicamChaves"
            && e.Error.Code == "Recurso.DefinitivoComBancasDiferentesDoPreliminar");
    }

    [Theory]
    [InlineData("segunda", "primeira")]
    [InlineData(null, null)]
    public async Task Publicacao_DefinitivoComMesmasBancasOuVazio_NaoRecusaPelaRegra(string? primeira, string? segunda)
    {
        ProcessoSeletivo processo = MontagemDoResultadoPorBanca.Criar();
        string[] definitivo = primeira is null ? [] : [primeira, segunda!];
        AnaliseDocumentalDeTeste.Declarar(processo);
        MontagemDoResultadoPorBanca.Declarar(processo, "RESULTADO_POR_BANCA", ["primeira", "segunda"], definitivo);
        Result resultado = await MontagemDoResultadoPorBanca.Publicar(processo);
        MontagemDoResultadoPorBanca.SemRecusas(resultado);
    }


}

internal static class MontagemDoResultadoPorBanca
{
    private static BancaRequerida Banca(string chave) => BancaRequerida.Criar(ChaveLocal.Criar(chave).Value,
        TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.AnaliseDocumental, PapelDaBanca.AvaliaOMerito), [], BancasDeTeste.Regra());

    internal static ProcessoSeletivo Criar() => ProcessoSeletivoConformeBuilder.Criar("Processo", [Banca("primeira"), Banca("segunda")], out _);

    internal static void DeclararSemDefinitivo(ProcessoSeletivo processo) => Declarar(processo, "RESULTADO_POR_BANCA", [], null);

    internal static void Declarar(ProcessoSeletivo processo, string forma, string[] preliminares, string[]? definitivos)
    {
        FaseCronograma fase = processo.CronogramaFases[0];
        ProdutoDaFase preliminar = Produto(PapelDaPublicacaoPrevista.Preliminar, preliminares);
        ProdutoDaFase[] produtos = definitivos is null ? [preliminar] : [preliminar, Produto(PapelDaPublicacaoPrevista.Definitivo, definitivos)];
        RegraRecursoFase regra = CriarRegra(forma, preliminar.Id);
        FaseCronograma alterada = FaseCronograma.Reidratar(fase.Chave, fase.Id,
            OrigensDoTipoDeFaseDeTeste.Da(fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas,
                fase.PermitePedidoDeReenvio, fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao).ComNome(fase.TipoFaseNome),
            new(fase.Ordem, fase.Inicio, fase.Fim, fase.UnidadeResponsavel),
            new([.. fase.Produtos, .. produtos], regra, [.. fase.TiposDeDecisao.Select(static t => t.Codigo())], fase.RegraDeHomologacao),
            [.. fase.BancasRequeridas]);
        processo.DefinirCronogramaFases([alterada], [], new([])).IsSuccess.Should().BeTrue();
    }

    private static RegraRecursoFase CriarRegra(string forma, Guid preliminarId) =>
        RegraRecursoFase.Criar(RegrasDoCatalogoDeTeste.PrazoContadoDaPublicacaoDoAto.Referencia(),
            ParametrosDoRecursoDeTeste.Declarados() with { FormaDeAberturaDoRecurso = forma, FormularioCodigo = HomologacaoDasInscricoesDeTeste.FormularioDoRecurso }, preliminarId,
            ProcedimentosDeRecurso.De([
                ProcedimentoDeRecursoDeclarado.De(TipoMotivoDeDecisao.HomologacaoDasInscricoes, null, RegrasDoCatalogoDeTeste.Recorrecao.Referencia()),
                ProcedimentoDeRecursoDeclarado.De(TipoMotivoDeDecisao.AnaliseDocumental, null, RegrasDoCatalogoDeTeste.Recorrecao.Referencia()),
            ])).Value!;

    private static ProdutoDaFase Produto(PapelDaPublicacaoPrevista papel, string[] chaves)
    {
        ProdutoDaFase produto = ProdutoDaFase.Criar("RESULTADO_DA_ANALISE_DOCUMENTAL", papel);
        produto.DefinirBancasQuePublicam([.. chaves.Select(static chave => ChaveLocal.Criar(chave).Value)]);
        return produto;
    }

    internal static async Task<Result> Publicar(ProcessoSeletivo processo)
    {
        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo);
        (Result resultado, _) = await servicos.PublicarAsync(processo.Id);
        return resultado;
    }

    internal static void SemRecusas(Result resultado) => resultado.Errors.Should().NotContain(e =>
        e.Error.Code == "Recurso.PreliminarPorBancaSemBancasQuePublicam" || e.Error.Code == "Recurso.DefinitivoComBancasDiferentesDoPreliminar");
}
