namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Opcoes;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A gravação das opções e dos limites de escolhas de um dado: substitui por inteiro, recusa tudo de uma vez, na ordem
/// das regras, e com qualquer recusa não grava nada.
/// </summary>
public sealed class DefinirOpcoesDoDadoTests
{
    private const string DadoGenerico = "DADO_OPCAO_DE_TESTE";
    private static readonly DadoDoCatalogoParaOpcoes VariosValores = new(OpcoesVemDoProcesso: true, AceitaVariosValores: true, [], "Nome do dado");

    /// <summary>Inscrição própria com cálculo local pelos pesos por área do ENEM: o processo que usa as edições do ENEM.</summary>
    private static ProcessoSeletivo ProcessoDoEnem()
    {
        ProcessoSeletivo processo = ApoioDoEnemComCalculoLocal.ProcessoConformeComEtapaQueCompoeNota();
        processo.DefinirClassificacao(ApoioDoEnemComCalculoLocal.ClassificacaoEnemLocal(QuadroPesoAreaEnemDeTeste.Completo()))
            .IsSuccess.Should().BeTrue();
        return processo;
    }

    private static ConfiguracaoClassificacao ClassificacaoImportadaDoEnem() =>
        ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = ProcessoConformeFactory.Regra(RegraDeCalculoDaNota.ClassificacaoImportada.Codigo(), "a"),
            RegraOrdemAlocacao = ProcessoConformeFactory.Regra(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), "c"),
            BaseadoEmEnem = true,
        }).Value!;

    private static void ExigirEdicoesRecusadas(ProcessoSeletivo processo)
    {
        string dado = EdicoesDoEnem.Dado;
        Recusas(Definir(processo, dado, [Opcao(dado, "2024")], null, 1))
            .Should().Equal(("dadoCodigo", EdicoesDoEnemErrorCodes.ConfiguracaoNaoPermitida));
        processo.OpcoesDosDados.Should().BeEmpty();
    }

    private static OpcaoDoDado Opcao(string dado, string codigo, int ordem = 0) => OpcaoDoDado.Criar(dado, codigo, $"Opção {codigo}", ordem).Value!;

    private static Result Definir(ProcessoSeletivo processo, string dado, IReadOnlyList<OpcaoDoDado> opcoes, int? minima, int? maxima) =>
        processo.DefinirOpcoesDoDado(dado, [.. opcoes.Select((o, i) => new OpcaoNoDocumento(i, o.Codigo, o.Rotulo))], minima, maxima, VariosValores, CatalogoDeLeiautesDoInep.Padrao);

    private static IEnumerable<(string? Campo, string Codigo)> Recusas(Result resultado) =>
        resultado.Errors.Select(static e => (e.Field, e.Error.Code));

    [Fact]
    public void Definir_CodigoInvalidoEOrigemIncompativel_RecusaNaOrdem()
    {
        Result resultado = ProcessoConformeFactory.Criar().DefinirOpcoesDoDado(DadoGenerico, [new(0, "", "x")], null, null,
            VariosValores with { OpcoesVemDoProcesso = false }, CatalogoDeLeiautesDoInep.Padrao);
        Recusas(resultado).Should().Equal(("opcoes[0].codigo", OpcoesDoDadoErrorCodes.CodigoInvalido),
            ("dadoCodigo", OpcoesDoDadoErrorCodes.OrigemDasOpcoesIncompativel));
    }

    [Fact]
    public void Definir_CodigosERotulosInvalidos_RecusaNaOrdem()
    {
        Result resultado = ProcessoConformeFactory.Criar().DefinirOpcoesDoDado(DadoGenerico, [new(0, "", ""), new(1, "A", "")], null, null,
            VariosValores, CatalogoDeLeiautesDoInep.Padrao);
        Recusas(resultado).Should().Equal(("opcoes[0].codigo", OpcoesDoDadoErrorCodes.CodigoInvalido),
            ("opcoes[0].rotulo", OpcoesDoDadoErrorCodes.RotuloInvalido), ("opcoes[1].rotulo", OpcoesDoDadoErrorCodes.RotuloInvalido));
    }

    [Fact]
    public void Definir_RotuloInvalidoECodigoRepetido_RecusaNaOrdem()
    {
        Result resultado = ProcessoConformeFactory.Criar().DefinirOpcoesDoDado(DadoGenerico, [new(0, "A", "A"), new(1, "A", "")], null, null,
            VariosValores, CatalogoDeLeiautesDoInep.Padrao);
        Recusas(resultado).Should().Equal(("opcoes[1].rotulo", OpcoesDoDadoErrorCodes.RotuloInvalido),
            ("opcoes[1].codigo", OpcoesDoDadoErrorCodes.CodigoRepetido));
    }

    [Fact]
    public void Definir_DoisCodigosInvalidos_NaoAcusaRepeticao()
    {
        Result resultado = ProcessoConformeFactory.Criar().DefinirOpcoesDoDado(DadoGenerico, [new(0, "", "A"), new(1, "", "B")], null, null,
            VariosValores, CatalogoDeLeiautesDoInep.Padrao);
        Recusas(resultado).Should().Equal(("opcoes[0].codigo", OpcoesDoDadoErrorCodes.CodigoInvalido),
            ("opcoes[1].codigo", OpcoesDoDadoErrorCodes.CodigoInvalido));
    }

    [Fact]
    public void Definir_EnemComCodigoInvalidoEAnoInvalido_RecusaNaPosicaoRecebida()
    {
        Result resultado = ProcessoDoEnem().DefinirOpcoesDoDado(EdicoesDoEnem.Dado, [new(0, "", "x"), new(1, "20x6", "y")], null, null,
            VariosValores, CatalogoDeLeiautesDoInep.Padrao);
        Recusas(resultado).Should().Equal(("opcoes[0].codigo", OpcoesDoDadoErrorCodes.CodigoInvalido),
            ("opcoes[1].codigo", EdicoesDoEnemErrorCodes.AnoDaEdicaoInvalido));
    }

    [Fact]
    public void Definir_CodigoInvalido_SuspendeComparacaoDaMaximaComOpcoes()
    {
        Result resultado = ProcessoConformeFactory.Criar().DefinirOpcoesDoDado(DadoGenerico, [new(0, "A", "A"), new(1, "", "B")], 0, 2,
            VariosValores, CatalogoDeLeiautesDoInep.Padrao);
        Recusas(resultado).Should().Equal(("opcoes[1].codigo", OpcoesDoDadoErrorCodes.CodigoInvalido));
    }

    [Fact]
    public void Definir_CodigoInvalidoEIntervaloInvertido_ComparaMinimaEMaxima()
    {
        Result resultado = ProcessoConformeFactory.Criar().DefinirOpcoesDoDado(DadoGenerico, [new(0, "", "B")], 3, 2,
            VariosValores, CatalogoDeLeiautesDoInep.Padrao);
        Recusas(resultado).Should().Equal(("opcoes[0].codigo", OpcoesDoDadoErrorCodes.CodigoInvalido),
            ("quantidadeMinimaDeEscolhas", OpcoesDoDadoErrorCodes.QuantidadeMinimaMaiorQueMaxima));
    }

    private static void Referenciar(ProcessoSeletivo processo, string dado, string codigo)
    {
        processo.DefinirRegrasDerivacao([
            ConfiguracaoDerivacaoDado.Criar("DADO_DERIVADO", [RegraDerivacaoConfigurada.Criar(0, "SIM",
                [CondicaoRegraDerivacao.Criar(0, dado, Operador.AlgumDe, JsonSerializer.SerializeToElement(new[] { codigo })).Value!]).Value!]).Value!,
        ]).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Definir_CodigoInvalidoEReferencia_SuspendeConferenciaDaReferencia()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        Referenciar(processo, DadoGenerico, "A");
        Result resultado = processo.DefinirOpcoesDoDado(DadoGenerico, [new(0, "", "B")], null, null, VariosValores, CatalogoDeLeiautesDoInep.Padrao);
        Recusas(resultado).Should().Equal(("opcoes[0].codigo", OpcoesDoDadoErrorCodes.CodigoInvalido));
    }

    [Fact]
    public void Definir_EnemNaoPermitidoEReferencia_RecusaNaOrdem()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        Referenciar(processo, EdicoesDoEnem.Dado, "2024");
        Result resultado = processo.DefinirOpcoesDoDado(EdicoesDoEnem.Dado, [new(0, "2025", "2025")], null, null, VariosValores, CatalogoDeLeiautesDoInep.Padrao);
        Recusas(resultado).Should().Equal(("opcoes", OpcoesDoDadoErrorCodes.OpcaoAindaReferenciada),
            ("dadoCodigo", EdicoesDoEnemErrorCodes.ConfiguracaoNaoPermitida));
    }

    [Fact(DisplayName = "As opções e os limites gravam juntos e saem por dado, na ordem recebida")]
    public void Grava_OpcoesELimites()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();

        Definir(processo, DadoGenerico, [Opcao(DadoGenerico, "B"), Opcao(DadoGenerico, "A")], 1, 2).IsSuccess.Should().BeTrue();

        OpcoesDoDado gravado = processo.OpcoesDosDados.Should().ContainSingle().Subject;
        gravado.Opcoes.Select(static o => o.Codigo).Should().Equal("B", "A");
        (gravado.QuantidadeMinimaDeEscolhas, gravado.QuantidadeMaximaDeEscolhas).Should().Be((1, 2));
    }

    [Fact(DisplayName = "A substituição é integral: limite omitido fica ausente e a lista vazia limpa as opções")]
    public void Substitui_PorInteiro()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        Definir(processo, DadoGenerico, [Opcao(DadoGenerico, "A")], 0, 1).IsSuccess.Should().BeTrue();

        Definir(processo, DadoGenerico, [], null, 3).IsSuccess.Should().BeTrue();

        OpcoesDoDado gravado = processo.OpcoesDosDados.Should().ContainSingle().Subject;
        gravado.Opcoes.Should().BeEmpty();
        (gravado.QuantidadeMinimaDeEscolhas, gravado.QuantidadeMaximaDeEscolhas).Should().Be((null, 3));
        processo.LimitesDeEscolhas.Should().ContainSingle();
    }

    [Fact]
    public void Definir_ListaVaziaComQuantidades_RecusaMaximaSemGravar()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();

        Result resultado = Definir(processo, DadoGenerico, [], 0, 1);

        Recusas(resultado).Should().Equal(("quantidadeMaximaDeEscolhas", OpcoesDoDadoErrorCodes.QuantidadeMaximaMaiorQueOpcoes));
        processo.OpcoesDosDados.Should().BeEmpty();
    }

    [Fact(DisplayName = "As recusas independentes saem todas juntas, na ordem das regras")]
    public void Recusa_TodasJuntas()
    {
        ProcessoSeletivo processo = ProcessoDoEnem();
        string dado = EdicoesDoEnem.Dado;
        OpcaoDoDado[] opcoes = [Opcao(dado, "24"), Opcao(dado, "2023", 1), Opcao(dado, "2024", 2), Opcao(dado, "2024", 3)];

        Result resultado = processo.DefinirOpcoesDoDado(dado, [.. opcoes.Select((o, i) => new OpcaoNoDocumento(i, o.Codigo, o.Rotulo))], 1, 0, VariosValores, CatalogoDeLeiautesDoInep.Padrao);

        Recusas(resultado).Should().Equal(
            ("opcoes[0].codigo", EdicoesDoEnemErrorCodes.AnoDaEdicaoInvalido),
            ("opcoes[1].codigo", EdicoesDoEnemErrorCodes.EdicaoSemLeiaute),
            ("quantidadeMaximaDeEscolhas", OpcoesDoDadoErrorCodes.QuantidadeMaximaInvalida),
            ("quantidadeMinimaDeEscolhas", EdicoesDoEnemErrorCodes.QuantidadeMinimaNaoConfiguravel),
            ("opcoes[3].codigo", OpcoesDoDadoErrorCodes.CodigoRepetido));
    }

    [Fact(DisplayName = "No dado genérico, mínima maior que a máxima e máxima acima das opções distintas saem juntas com a origem")]
    public void Recusa_RelacoesEOrigem()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        DadoDoCatalogoParaOpcoes semOpcoesDoProcesso = VariosValores with { OpcoesVemDoProcesso = false };

        Result resultado = processo.DefinirOpcoesDoDado(
            DadoGenerico, [new OpcaoNoDocumento(0, "A", "Opção A"), new OpcaoNoDocumento(1, "A", "Opção A")], 3, 2, semOpcoesDoProcesso, CatalogoDeLeiautesDoInep.Padrao);

        Recusas(resultado).Should().Equal(
            ("dadoCodigo", OpcoesDoDadoErrorCodes.OrigemDasOpcoesIncompativel),
            ("opcoes[1].codigo", OpcoesDoDadoErrorCodes.CodigoRepetido),
            ("quantidadeMinimaDeEscolhas", OpcoesDoDadoErrorCodes.QuantidadeMinimaMaiorQueMaxima),
            ("quantidadeMaximaDeEscolhas", OpcoesDoDadoErrorCodes.QuantidadeMaximaMaiorQueOpcoes));
    }

    [Fact(DisplayName = "A mínima inválida não entra na comparação com a máxima; o dado de valor único recusa os limites e só isso")]
    public void Recusa_CortesDasQuantidades()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        Recusas(Definir(processo, DadoGenerico, [Opcao(DadoGenerico, "A")], -1, 1)).Should().Equal(
            ("quantidadeMinimaDeEscolhas", OpcoesDoDadoErrorCodes.QuantidadeMinimaInvalida));

        DadoDoCatalogoParaOpcoes valorUnico = VariosValores with { AceitaVariosValores = false };
        Recusas(processo.DefinirOpcoesDoDado(DadoGenerico, [new OpcaoNoDocumento(0, "A", "Opção A")], -1, 0, valorUnico, CatalogoDeLeiautesDoInep.Padrao))
            .Should().Equal(
                ("quantidadeMinimaDeEscolhas", OpcoesDoDadoErrorCodes.LimitesNaoPermitidos),
                ("quantidadeMaximaDeEscolhas", OpcoesDoDadoErrorCodes.LimitesNaoPermitidos));
    }

    [Theory(DisplayName = "A mínima declarada nas edições do ENEM é recusada com qualquer valor, inclusive 1, e nada é gravado")]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Enem_MinimaDeclarada_Recusa(int minima)
    {
        ProcessoSeletivo processo = ProcessoDoEnem();
        string dado = EdicoesDoEnem.Dado;

        Result resultado = Definir(processo, dado, [Opcao(dado, "2024"), Opcao(dado, "2025", 1)], minima, 2);

        Recusas(resultado).Should().Equal(("quantidadeMinimaDeEscolhas", EdicoesDoEnemErrorCodes.QuantidadeMinimaNaoConfiguravel));
        processo.OpcoesDosDados.Should().BeEmpty();
    }

    [Fact(DisplayName = "As edições do ENEM com só a máxima são aceitas")]
    public void Enem_SoMaxima_Aceita()
    {
        ProcessoSeletivo processo = ProcessoDoEnem();
        string dado = EdicoesDoEnem.Dado;

        Definir(processo, dado, [Opcao(dado, "2024"), Opcao(dado, "2025", 1)], null, 2).IsSuccess.Should().BeTrue();

        processo.OpcoesDosDados.Should().ContainSingle().Which.QuantidadeMaximaDeEscolhas.Should().Be(2);
    }

    [Fact(DisplayName = "As edições do ENEM sem classificação baseada em ENEM são recusadas")]
    public void Enem_SemClassificacao_Recusa()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        string dado = EdicoesDoEnem.Dado;

        Recusas(Definir(processo, dado, [Opcao(dado, "2024")], null, 1))
            .Should().Equal(("dadoCodigo", EdicoesDoEnemErrorCodes.ConfiguracaoNaoPermitida));
    }

    [Fact(DisplayName = "As edições do ENEM com a classificação do ENEM importada, sem cálculo local, são recusadas")]
    public void Enem_ClassificacaoImportadaDoEnem_Recusa()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        processo.DefinirClassificacao(ClassificacaoImportadaDoEnem()).IsSuccess.Should().BeTrue();

        ExigirEdicoesRecusadas(processo);
    }

    [Fact(DisplayName = "As edições do ENEM no processo que importa candidatos de fora são recusadas, mesmo com cálculo local pelo ENEM")]
    public void Enem_CandidatosDeFora_Recusa()
    {
        ProcessoSeletivo processo = ApoioConformidadePublicabilidadeEstrutural.ProcessoConforme(
            [ApoioConformidadePublicabilidadeEstrutural.OfertaAmpla(10, ApoioConformidadePublicabilidadeEstrutural.GrupoTecnologica)]);
        processo.Identidade.OrigemCandidatos.Should().Be(OrigemCandidatos.ImportacaoExterna);
        processo.DefinirClassificacao(ApoioDoEnemComCalculoLocal.ClassificacaoEnemLocal(QuadroPesoAreaEnemDeTeste.Completo()))
            .IsSuccess.Should().BeTrue();

        ExigirEdicoesRecusadas(processo);
    }

    [Fact(DisplayName = "As edições do ENEM com cálculo local que não usa o ENEM são recusadas")]
    public void Enem_CalculoLocalSemEnem_Recusa()
    {
        ProcessoSeletivo processo = ApoioDoEnemComCalculoLocal.ProcessoConformeComEtapaQueCompoeNota();
        processo.DefinirClassificacao(ConfiguracaoClassificacao.Criar(
                ApoioDaConfiguracaoClassificacao.DeclaracaoMediaPonderada() with { EscalaNotaFinal = 100m }).Value!)
            .IsSuccess.Should().BeTrue();

        ExigirEdicoesRecusadas(processo);
    }

    [Fact(DisplayName = "Com uma recusa, as opções e os limites gravados ficam como estavam")]
    public void Recusa_NaoGravaParcialmente()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        Definir(processo, DadoGenerico, [Opcao(DadoGenerico, "A"), Opcao(DadoGenerico, "B", 1)], 1, 2).IsSuccess.Should().BeTrue();
        IReadOnlyList<OpcaoDoDado> opcoesAntes = processo.OpcoesDeclaradas;
        IReadOnlyList<LimitesDeEscolhasDoDado> limitesAntes = processo.LimitesDeEscolhas;

        Definir(processo, DadoGenerico, [Opcao(DadoGenerico, "C")], 0, 5).IsFailure.Should().BeTrue();

        processo.OpcoesDeclaradas.Should().Equal(opcoesAntes);
        processo.LimitesDeEscolhas.Should().Equal(limitesAntes);
    }

    [Fact(DisplayName = "A conferência da publicação acusa cada propriedade ausente; a mínima efetiva do ENEM é 1")]
    public void Completude_ParaPublicar()
    {
        OpcoesDoDado incompleta = new(DadoGenerico, [], null, null);

        RegrasDasOpcoesDoDado.OpcoesCompletasParaPublicar(incompleta, aceitaVariosValores: true)
            .Select(static e => (e.Field, e.Error.Code)).Should().Equal(
                ("opcoes", OpcoesDoDadoErrorCodes.ConfiguracaoIncompleta),
                ("quantidadeMinimaDeEscolhas", OpcoesDoDadoErrorCodes.ConfiguracaoIncompleta),
                ("quantidadeMaximaDeEscolhas", OpcoesDoDadoErrorCodes.ConfiguracaoIncompleta));
        RegrasDasOpcoesDoDado.MinimaEfetiva(incompleta).Should().Be(0);
        RegrasDasOpcoesDoDado.MinimaEfetiva(incompleta with { DadoCodigo = EdicoesDoEnem.Dado }).Should().Be(1);
    }
}
