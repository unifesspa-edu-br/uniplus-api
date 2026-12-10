namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ConferenciaDaConfiguracao;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConferenciaDoCadastroDoProcessoTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly IReadOnlyDictionary<string, DadoDoCatalogoParaOpcoes> Dados = new Dictionary<string, DadoDoCatalogoParaOpcoes>(StringComparer.Ordinal);

    [Theory]
    [InlineData("nome", IdentidadeDoProcessoDeclarada.CampoDoNome)]
    [InlineData("tipo", IdentidadeDoProcessoDeclarada.CampoDoTipoDeProcesso)]
    [InlineData("unidade", IdentidadeDoProcessoDeclarada.CampoDaUnidadeAdministradora)]
    [InlineData("origem", IdentidadeDoProcessoDeclarada.CampoDaOrigemDosCandidatos)]
    [InlineData("identificador", IdentidadeDoProcessoDeclarada.CampoDoIdentificadorLegivel)]
    [InlineData("localidade", IdentidadeDoProcessoDeclarada.CampoDaLocalidade)]
    public void Conferir_CampoMinimoAusente_RecusaOCampo(string ausente, string campo)
    {
        ConfiguracaoDeclarada configuracao = ComCampoAusente(ProcessoConformeFactory.Criar().Declaracao(), ausente);

        ConferenciaDoCadastroDoProcesso.Conferir(configuracao, Dados).Should().ContainSingle(causa => causa.Field == campo);
    }

    [Theory]
    [InlineData("tipo", IdentidadeDoProcessoDeclarada.CampoDoTipoDeProcesso)]
    [InlineData("unidade", IdentidadeDoProcessoDeclarada.CampoDaUnidadeAdministradora)]
    [InlineData("identificador", IdentidadeDoProcessoDeclarada.CampoDoIdentificadorLegivel)]
    [InlineData("localidade", IdentidadeDoProcessoDeclarada.CampoDaLocalidade)]
    public void Conferir_ParteRecusada_NaoRepeteAusencia(string ausente, string campo)
    {
        ConfiguracaoDeclarada configuracao = ComCampoAusente(ProcessoConformeFactory.Criar().Declaracao(), ausente);
        OrigemNoDocumento origem = OrigemNoDocumento.Identidade.ComParteRecusadaNaIdentificacao(campo, new DomainError("recusa", "Parte recusada."));

        ConferenciaDoCadastroDoProcesso.Conferir(configuracao.ComOrigemDoDocumento(origem), Dados)
            .Select(causa => causa.Error.Code).Should().Equal("recusa");
    }

    [Fact]
    public void Conferir_EtapaSemFase_NaoExigeCompletude()
    {
        ProcessoSeletivo processo = ProcessoParaCongelarPorAssunto.Criar();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaBuilder.Do(processo)
            .ComEtapa(ProcessoParaCongelarPorAssunto.EtapaDeProva("Prova", 60, null)).Montar();

        ConferenciaDoCadastroDoProcesso.Conferir(configuracao, Dados).Should().BeEmpty();
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Conferir_TaxaOuFadaNaoDeclarado_NaoExigeCompletude(bool declararTaxa, bool declararFada)
    {
        ConfiguracaoDeclarada configuracao = ProcessoConformeFactory.Criar(declararTaxa: declararTaxa, declararFada: declararFada).Declaracao();

        ConferenciaDoCadastroDoProcesso.Conferir(configuracao, Dados).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_SemFases_NaoExigeCompletude()
    {
        ConfiguracaoDeclarada original = ProcessoConformeFactory.Criar().Declaracao();
        ConfiguracaoDeclarada configuracao = new(original.Identidade, new CronogramaDeclarado(original.Cronograma.Localidade, null, []),
            new AvaliacaoDeclarada([], [], null), original.Vagas, original.Exigencias, original.Coleta, original.DivulgacaoETaxa);

        ConferenciaDoCadastroDoProcesso.Conferir(configuracao, Dados).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_FasesComMesmaOrdem_RecusaOrdemDuplicada()
    {
        ProcessoSeletivo processo = ProcessoParaCongelarPorAssunto.Criar();
        FaseCronograma repetida = new ModeloDeFase("OUTRA_FASE", processo.CronogramaFases[0].Ordem).Criar();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaBuilder.Do(processo).ComFase(repetida).Montar();

        ConferenciaDoCadastroDoProcesso.Conferir(configuracao, Dados).Should()
            .Contain(causa => causa.Error.Code == "ProcessoSeletivo.OrdemFaseDuplicada");
    }

    [Fact]
    public void Conferir_EtapaCitaFaseComCronogramaVazio_RecusaFaseInexistente()
    {
        ConfiguracaoDeclarada original = ProcessoConformeFactory.Criar().Declaracao();
        EtapaProcesso etapa = ProcessoParaCongelarPorAssunto.EtapaDeProva("Prova", 1, "FASE_INEXISTENTE");
        ConfiguracaoDeclarada configuracao = new(original.Identidade, new CronogramaDeclarado(original.Cronograma.Localidade, null, []),
            new AvaliacaoDeclarada([etapa], [], null), original.Vagas, original.Exigencias, original.Coleta, original.DivulgacaoETaxa);

        ConferenciaDoCadastroDoProcesso.Conferir(configuracao, Dados).Should()
            .Contain(causa => causa.Error.Code == "ProcessoSeletivo.EtapaSemFaseNoCronograma");
    }

    [Fact]
    public void Conferir_RecusasEmAssuntosDiferentes_AcumulaNaOrdem()
    {
        ProcessoSeletivo processo = ProcessoParaCongelarPorAssunto.Criar();
        EtapaProcesso primeira = processo.Etapas[0];
        EtapaProcesso repetida = ProcessoParaCongelarPorAssunto.EtapaDeProva("Outra prova", primeira.Ordem, primeira.FaseCodigo);
        EtapaProcesso invalida = new ModeloDeEtapa("Etapa inválida") { Ordem = 60, FaseCodigo = primeira.FaseCodigo, Inicio = Inicio, Fim = Inicio.AddDays(-1) }.Adotada();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaBuilder.Do(processo).SemNome()
            .ComFase(ProcessoParaCongelarPorAssunto.FaseComPeriodoInvertido()).ComEtapa(invalida).ComEtapa(repetida).Montar();

        ConferenciaDoCadastroDoProcesso.Conferir(configuracao, Dados).Select(causa => causa.Error.Code).Should().Equal(
            "ProcessoSeletivo.NomeAusente", "FaseCronograma.JanelaInvertida", "EtapaProcesso.JanelaInvertida", "ProcessoSeletivo.OrdemEtapaDuplicada");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Conferir_OpcaoSemConfiguracao_RecusaSomenteQuandoReferenciada(bool referenciada)
    {
        ConfiguracaoDeclarada configuracao = ConfiguracaoComOpcaoSemConfiguracao(referenciada);
        FieldError[] recusas = [.. ConferenciaDoCadastroDoProcesso.Conferir(configuracao, Dados)];
        if (referenciada) recusas.Should().ContainSingle(erro => erro.Field == "coleta.opcoesDosDados" && erro.Error.Code == OpcoesDoDadoErrorCodes.OpcaoAindaReferenciada);
        else recusas.Should().BeEmpty();
    }

    private static ConfiguracaoDeclarada ConfiguracaoComOpcaoSemConfiguracao(bool referenciada)
    {
        ConfiguracaoDeclarada original = ProcessoConformeFactory.Criar().Declaracao();
        ColetaDeclarada coleta = original.Coleta;
        DadoColetado campo = DadoColetadoDeTeste.Coletando("DADO", 0).ComOrigem(OrigemValoresColeta.OpcoesDoProcesso).Construir();
        campo.VincularFormulario(coleta.Formularios[0]);
        ConfiguracaoDerivacaoDado[] regras = referenciada ? [RegraComReferencia()] : [];
        ColetaDeclarada nova = ColetaDeclarada.ComOpcoesDosDados([], [campo], coleta.GruposColetados, coleta.Formularios,
            coleta.TermosExigidos, regras, coleta.ReferenciaTemporalDados);
        return new(original.Identidade, original.Cronograma, original.Avaliacao,
            original.Vagas, original.Exigencias, nova, original.DivulgacaoETaxa);
    }

    private static ConfiguracaoDerivacaoDado RegraComReferencia() => ConfiguracaoDerivacaoDado.Criar("DERIVADO",
        [RegraDerivacaoConfigurada.Criar(0, "SIM", [CondicaoRegraDerivacao.Criar(0, "DADO", Operador.AlgumDe,
            JsonSerializer.SerializeToElement(new[] { "A" })).Value!]).Value!]).Value!;

    private static ConfiguracaoDeclarada ComCampoAusente(ConfiguracaoDeclarada original, string ausente)
    {
        IdentidadeDoProcessoDeclarada identidade = original.Identidade;
        IdentidadeDoProcessoDeclarada alterada = new(ausente == "nome" ? null : identidade.Nome,
            ausente == "origem" ? null : identidade.OrigemCandidatos, ausente == "identificador" ? null : identidade.IdentificadorLegivel,
            ausente == "tipo" ? null : identidade.TipoProcesso, ausente == "unidade" ? null : identidade.UnidadeAdministradora);
        CronogramaDeclarado cronograma = new(ausente == "localidade" ? null : original.Cronograma.Localidade,
            original.Cronograma.AlgoritmoContagemPrazo, original.Cronograma.CronogramaFases);
        return new(alterada, cronograma, original.Avaliacao, original.Vagas, original.Exigencias, original.Coleta, original.DivulgacaoETaxa);
    }
}
