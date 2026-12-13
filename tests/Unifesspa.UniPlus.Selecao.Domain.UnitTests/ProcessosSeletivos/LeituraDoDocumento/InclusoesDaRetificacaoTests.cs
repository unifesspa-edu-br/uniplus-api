namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;

public sealed class InclusoesDaRetificacaoTests
{
    [Fact]
    public void Ler_SemPartesNovas_NaoIncluiPartes()
    {
        InclusoesLidas lidas = Ler(Documento(Fase(0, "existente")));
        lidas.Fases.Should().BeEmpty();
        lidas.Etapas.Should().BeEmpty();
        lidas.Recusas.Should().BeEmpty();
    }

    [Fact]
    public void Ler_FaseNovaAoFim_AcrescentaComOrdemSeguinte()
    {
        InclusoesLidas lidas = Ler(Documento(Fase(0, "existente"), Fase(1, "nova", "RESULTADO")));
        lidas.Fases.Should().ContainSingle().Which.Ordem.Should().Be(2);
        lidas.Origem.PosicaoDeOrigem("fases", 1).Should().Be(1);
    }

    [Fact]
    public void Ler_FaseNovaNoMeio_ReposicionaAoFim()
    {
        InclusoesLidas lidas = Ler(Documento(Fase(0, "nova", "RESULTADO"), Fase(1, "existente")));
        lidas.Fases.Should().ContainSingle().Which.Ordem.Should().Be(2);
        lidas.Origem.PosicaoDeOrigem("fases", 1).Should().Be(0);
        lidas.Origem.PosicaoDeOrigem("fases", 0).Should().Be(1);
    }

    [Theory]
    [InlineData("nova", "RESULTADO")]
    [InlineData("existente", "INSCRICAO")]
    public void Ler_EtapaCitaFaseDoResultado_ResolveAFase(string chave, string codigo)
    {
        DeclaracoesDoDocumento documento = Documento(Fase(0, "existente"), Fase(1, "nova", "RESULTADO")) with
        { Etapas = [Etapa(0, "etapa", fase: chave)] };
        InclusoesLidas lidas = Ler(documento);
        lidas.Etapas.Should().ContainSingle().Which.FaseCodigo.Should().Be(codigo);
        lidas.Recusas.Should().BeEmpty();
    }

    [Fact]
    public void Ler_EtapaCitaFaseInexistente_RecusaNoPonteiroEnviado()
    {
        DeclaracoesDoDocumento documento = Documento(Fase(0, "existente")) with
        { Etapas = [Etapa(3, "etapa", fase: "ausente")] };
        InclusoesLidas lidas = Ler(documento);
        lidas.Recusas.Should().ContainSingle().Which.Causa.Field.Should().Be("/etapas/3/faseChave");
    }

    [Fact]
    public void Ler_TipoDeFaseAusente_RecusaNaPosicaoEnviada()
    {
        InclusoesLidas lidas = Ler(Documento(Fase(0, "existente"), Fase(4, "nova", "AUSENTE")));
        lidas.Fases.Should().BeEmpty();
        lidas.Recusas.Should().ContainSingle().Which.Causa.Field.Should().Be("/cronograma/fases/4/tipoFaseCodigo");
    }

    [Fact]
    public void Ler_ParteNovaComUnidadeInexistente_UsaPosicoesCanonicaEEnviada()
    {
        InclusoesLidas lidas = Ler(Documento(Fase(0, "nova", "RESULTADO", "AUSENTE"), Fase(1, "existente")));
        lidas.Recusas.Should().ContainSingle().Which.Caminho.Should().Be("fases[1].unidadeResponsavel");
        lidas.Recusas.Single().Causa.Field.Should().Be("/cronograma/fases/0/unidadeResponsavelCodigo");
    }

    [Fact]
    public void Ler_EtapaNovaAntesDaExistente_ReordenaEPreservaPonteiro()
    {
        EtapaProcesso existente = EtapasLidasDeTeste.Ler(Etapa(0, "anterior")).Etapas.Single();
        ConfiguracaoDeclarada configuracao = ConfiguracaoExistente().ComPartesIncluidas([], [existente]);
        DeclaracoesDoDocumento documento = Documento(Fase(0, "existente")) with
        { Etapas = [Etapa(0, "nova", fase: "ausente"), Etapa(1, "anterior")] };
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(documento, CadastrosCompletos(), configuracao);
        lidas.Etapas.Single().Ordem.Should().Be(2);
        lidas.Recusas.Single().Caminho.Should().Be("etapas[1].faseCodigo");
        lidas.Recusas.Single().Causa.Field.Should().Be("/etapas/0/faseChave");
        lidas.Origem.PosicaoDeOrigem("etapas", 1).Should().Be(0);
    }

    [Fact]
    public void Ler_IdentificadorDeOutroProcesso_IgnoraIdentificador()
    {
        Guid idDeOutroProcesso = ConfiguracaoExistente().Cronograma.CronogramaFases.Single().Id;
        JsonObject documento = new()
        {
            ["cronograma"] = new JsonObject
            {
                ["fases"] = new JsonArray(
            new JsonObject { ["id"] = idDeOutroProcesso.ToString(), ["chave"] = "nova", ["tipoFaseCodigo"] = "RESULTADO" })
            }
        };
        InclusoesLidas lidas = Ler(DeclaracoesDoDocumentoLidas.De(documento));
        lidas.Fases.Should().ContainSingle().Which.Id.Should().NotBe(idDeOutroProcesso);
        lidas.Fases.Single().Chave.Valor.Should().Be("nova");
    }

    [Fact]
    public void Ler_ReferenciaTemporalEmFaseNova_ResolveFaseExistente()
    {
        ConfiguracaoDeclarada configuracao = ConfiguracaoExistente();
        FaseNoDocumento nova = Fase(0, "nova", "RESULTADO") with { ReferenciaTemporalDosDados = new("FIM_FASE", null, "existente") };
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(Documento(nova, Fase(1, "existente")), CadastrosCompletos(), configuracao);
        lidas.Fases.Single().ReferenciaTemporalDosDados!.FaseId.Should().Be(configuracao.Cronograma.CronogramaFases.Single().Id);
    }

    [Fact]
    public void ComPartesIncluidas_PartesLidas_FicamAoFimSemAlterarOriginal()
    {
        ConfiguracaoDeclarada anterior = ConfiguracaoExistente();
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(Documento(Fase(0, "nova", "RESULTADO")), CadastrosCompletos(), anterior);
        ConfiguracaoDeclarada seguinte = anterior.ComPartesIncluidas(lidas.Fases, lidas.Etapas);
        anterior.Cronograma.CronogramaFases.Should().ContainSingle();
        seguinte.Cronograma.CronogramaFases.Select(f => f.Chave.Valor).Should().Equal("existente", "nova");
    }

    [Fact]
    public void Ler_FaseNovaAntesDaExistente_ConverteRecusaDoPrazo()
    {
        ConfiguracaoDeclarada basePublicada = ConfiguracaoExistente();
        FaseNoDocumento nova = Fase(0, "nova", "RESULTADO") with { Janela = new(LidoEm, LidoEm.AddDays(2)) };
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(Documento(nova, Fase(1, "existente")), CadastrosCompletos(), basePublicada);
        AndamentoDasFases andamento = new(
            basePublicada.Cronograma.CronogramaFases, [], new() { Instante = LidoEm, FasesIniciadas = new([]), ItensPublicados = new HashSet<IdentidadeDoItemDoEdital>() });
        IReadOnlyList<FieldError> erros = ConferenciaDosPrazosDaRetificacao.Conferir(
            [.. basePublicada.Cronograma.CronogramaFases, .. lidas.Fases], [], andamento);
        Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas.PonteiroNoDocumento.Converter(erros, lidas.Origem)
            .Select(e => (e.Field, e.Error.Code)).Should().ContainSingle().Which.Should().Be(
                ("/cronograma/fases/0/inicio", "Retificacao.FaseNovaJaIniciada"));
    }

    private static InclusoesLidas Ler(DeclaracoesDoDocumento documento) =>
        InclusoesDaRetificacao.Ler(documento, CadastrosCompletos(), ConfiguracaoExistente());

    private static ConfiguracaoDeclarada ConfiguracaoExistente()
    {
        ConfiguracaoDeclarada raiz = Configuracao(DocumentoLidoDeTeste.Ler(Documento(Fase(0, "existente"))));
        return new(raiz.Identidade, raiz.Cronograma, new AvaliacaoDeclarada([], [], null), raiz.Vagas, raiz.Exigencias, raiz.Coleta, raiz.DivulgacaoETaxa);
    }

    private static CadastrosCitadosNoDocumento CadastrosCompletos()
    {
        CadastrosCitadosNoDocumento fases = Cadastros();
        CadastrosCitadosNoDocumento etapas = CadastrosDasEtapas();
        return new(LidoEm) { TiposFase = fases.TiposFase, Unidades = fases.Unidades, TiposDeEtapa = etapas.TiposDeEtapa, Catalogo = etapas.Catalogo };
    }
}
