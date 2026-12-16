namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ConferenciaDaConfiguracao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class ParteRecusadaNomeadaNosMotivosDeDecisaoTests
{
    private const string Tipos = "motivos_escolhidos_de_tipo_declarado_pelo_lugar";
    private const string Cobertura = "motivos_cobrem_as_decisoes_do_processo";

    [Theory]
    [InlineData(Tipos)]
    [InlineData(Cobertura)]
    public void Item_TipoDeFaseInexistente_CitaPosicaoSemDadosDigitados(string codigo)
    {
        IdentificacaoECronogramaLidos lidos = Ler(Documento(Fase(0, "chave-sentinela", "TIPO-SENTINELA")));
        ItemConformidade item = Item(Configuracao(lidos), codigo);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: fase na posição 1 da lista de fases do documento)");
        item.Mensagem.Should().NotContain("sentinela").And.NotContain("SENTINELA").And.NotContain("Chave");
    }

    [Theory]
    [InlineData(Tipos, "fases[0].tiposDeDecisao")]
    [InlineData(Cobertura, "fases[0].tiposDeDecisao")]
    [InlineData(Tipos, "etapas[1].tiposDeDecisao")]
    [InlineData(Cobertura, "etapas[1].tiposDeDecisao")]
    public void Item_TiposDeDecisaoRecusados_CitaLugar(string codigo, string caminho)
    {
        ProcessoSeletivo processo = ProcessoParaMotivos.Rascunho();
        bool fase = string.Equals(caminho, "fases[0].tiposDeDecisao", StringComparison.Ordinal);
        string nome = fase
            ? processo.CronogramaFases.OrderBy(f => f.Ordem).First().Declaracao().Citada.Nome!
            : "Prova discursiva";
        string rotulo = fase ? "fases" : "etapas";
        ItemConformidade item = Item(Lida(processo.CronogramaFases, processo.Etapas, ComPartesRecusadas(caminho), processo.Declaracao()), codigo);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith($"({rotulo} com declaração recusada: \"{nome}\")");
        item.Mensagem.Should().NotContain("Chave").And.NotContain("tiposDeDecisao");
    }

    [Fact]
    public void Cobertura_RegraDeHomologacaoRecusada_CitaFaseUmaVez()
    {
        ProcessoSeletivo processo = ProcessoParaMotivos.Rascunho();
        string nome = processo.CronogramaFases.OrderBy(f => f.Ordem).First().Declaracao().Citada.Nome!;
        OrigemNoDocumento origem = ComPartesRecusadas("fases[0].tiposDeDecisao", "fases[0].regraDeHomologacao");
        ItemConformidade item = Item(Lida(processo.CronogramaFases, processo.Etapas, origem, processo.Declaracao()), Cobertura);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith($"(fases com declaração recusada: \"{nome}\")");
    }

    [Fact]
    public void Cobertura_SomenteRegraDeHomologacaoRecusada_CitaFase()
    {
        ProcessoSeletivo processo = ProcessoParaMotivos.Rascunho();
        string nome = processo.CronogramaFases.OrderBy(f => f.Ordem).First().Declaracao().Citada.Nome!;
        OrigemNoDocumento origem = ComPartesRecusadas("fases[0].regraDeHomologacao");
        ItemConformidade item = Item(Lida(processo.CronogramaFases, processo.Etapas, origem, processo.Declaracao()), Cobertura);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith($"(fases com declaração recusada: \"{nome}\")");
    }

    [Fact]
    public void Cobertura_FaltaDeMotivosSemRecusa_FicaPendenteSemCitacao()
    {
        ProcessoSeletivo processo = ProcessoParaMotivos.Rascunho("CADASTRO_UNICO");
        ItemConformidade item = Item(processo.Declaracao(), Cobertura);

        item.Ok.Should().BeFalse();
        item.Mensagem.Should().NotContain("com declaração recusada");
    }

    [Fact]
    public void Tipos_RegraDeHomologacaoRecusada_NaoAcrescentaCitacao()
    {
        ProcessoSeletivo processo = ProcessoParaMotivos.Rascunho();
        ItemConformidade item = Item(Lida(processo.CronogramaFases, processo.Etapas, ComPartesRecusadas("fases[0].regraDeHomologacao"), processo.Declaracao()), Tipos);

        item.Ok.Should().BeTrue();
        item.Mensagem.Should().NotContain("com declaração recusada");
    }

    private static ItemConformidade Item(ConfiguracaoDeclarada configuracao, string codigo) =>
        ItensDosMotivosDeDecisao.Avaliar(configuracao, new MotivosEscolhidos([], 1)).Single(item => item.Codigo == codigo);
}
