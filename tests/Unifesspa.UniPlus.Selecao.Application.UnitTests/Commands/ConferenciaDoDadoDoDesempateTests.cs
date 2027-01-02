namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConferenciaDoDadoDoDesempateTests
{
    private static readonly IReadOnlySet<string> NenhumDado = new HashSet<string>(StringComparer.Ordinal);

    private const string DadoNaoColetado = "PROFESSOR_RURAL";

    [Fact(DisplayName = "Critério que cita dado do catálogo que o processo não coleta é recusado no campo do dado, com a ordem do critério")]
    public void Conferir_DadoDoCatalogoNaoColetado_Recusa()
    {
        ProcessoSeletivo processo = ProcessoComCriterios(CriterioSobre(1, DadoNaoColetado));

        IReadOnlyList<FieldError> recusas = Conferir(processo, Catalogo(DadoDoCatalogo(OrigemDado.Declarado, "CAMPO_FORMULARIO:PROFESSOR_RURAL")));

        recusas.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Field = "classificacao.criterios[0].parametros.dado",
            Error = new
            {
                Code = DocumentoExigidoErrorCodes.DadoNaoColetadoPeloProcesso,
                Message = "O dado 'PROFESSOR_RURAL', citado pelo critério de desempate 1, não é coletado nem derivado pelo processo.",
            },
        });
    }

    [Fact(DisplayName = "Critério que cita dado que o processo coleta é aceito")]
    public void Conferir_DadoColetado_Aceita() =>
        Conferir(ProcessoComCriterios(CriterioSobre(1, "COR_RACA")), Catalogo()).Should().BeEmpty();

    [Fact(DisplayName = "Critério que cita dado que o processo deriva é aceito")]
    public void Conferir_DadoDerivado_Aceita()
    {
        ProcessoSeletivo processo = ProcessoComCriterios(CriterioSobre(1, "REGIME_DE_VAGA"));
        processo.DefinirRegrasDerivacao(
            [ConfiguracaoDerivacaoDado.Criar("REGIME_DE_VAGA", [RegraDerivacaoConfigurada.Criar(0, "AC", null).Value!]).Value!]).IsSuccess.Should().BeTrue();

        Conferir(processo, Catalogo()).Should().BeEmpty();
    }

    [Fact(DisplayName = "Critério que cita dado que o sistema calcula do candidato é aceito")]
    public void Conferir_DadoCalculadoPeloSistema_Aceita() =>
        Conferir(
            ProcessoComCriterios(CriterioSobre(1, DadoNaoColetado)),
            Catalogo(DadoDoCatalogo(OrigemDado.Calculado, "ATRIBUTO_CANDIDATO:PROFESSOR_RURAL"))).Should().BeEmpty();

    [Fact(DisplayName = "Critério que cita dado de integração com outro sistema é recusado")]
    public void Conferir_DadoDeIntegracao_Recusa() =>
        Conferir(
            ProcessoComCriterios(CriterioSobre(1, VinculoComAUnifesspaDeTeste.Codigo)),
            Catalogo(VinculoComAUnifesspaDeTeste.Dado)).Should().ContainSingle()
            .Which.Error.Code.Should().Be(DocumentoExigidoErrorCodes.DadoNaoColetadoPeloProcesso);

    [Theory(DisplayName = "O dado calculado pelo sistema e o resumo de grupo valem quando o que os alimenta foi enviado e não adotado")]
    [InlineData("ATRIBUTO_CANDIDATO:IDADE_MEMBRO_FAMILIA", "IDADE_MEMBRO_FAMILIA", "DATA_NASCIMENTO_MEMBRO_FAMILIA", null, true)]
    [InlineData("ATRIBUTO_CANDIDATO:IDADE_MEMBRO_FAMILIA", "IDADE_MEMBRO_FAMILIA", "DATA_NASCIMENTO_MEMBRO_FAMILIA", "FAMILIA", false)]
    [InlineData("RESUMO_DE_GRUPO:TEM_RENDA", DadoNaoColetado, "TEM_RENDA", "FAMILIA", true)]
    [InlineData("RESUMO_DE_GRUPO:TEM_RENDA", DadoNaoColetado, "TEM_RENDA", null, false)]
    public void Conferir_DadoAlimentadoPorParteNaoAdotada(string binding, string citado, string enviado, string? grupo, bool aceito)
    {
        ProcessoSeletivo processo = ProcessoComCriterios(CriterioSobre(1, citado));
        OrigemNoDocumento origem = OrigemNoDocumento.DasPartesNaoAdotadas([], [], [new(enviado, grupo, true)]);

        Dictionary<string, DadoCandidatoView> catalogo = Catalogo(
            DadoDoCatalogo(OrigemDado.Calculado, binding) with { Codigo = citado }, DadoDoCatalogo(OrigemDado.Declarado, $"CAMPO_FORMULARIO:{enviado}") with { Codigo = enviado });

        ConferenciaDoDadoDoDesempate.Conferir(processo, catalogo, origem).Should().HaveCount(aceito ? 0 : 1);
    }

    [Fact(DisplayName = "Cada critério com dado fora do processo é recusado no campo dele, na ordem, e o campo conta os critérios que não citam dado")]
    public void Conferir_DoisDadosForaDoProcesso_RecusaUmaPorCriterio()
    {
        CriterioDesempate idoso = CriterioDesempate.Criar(
            1, ReferenciaRegra.De(RegraDeDesempate.Idoso.Codigo(), "v1", ProcessoSeletivoConformeBuilder.HashFixo), new ParametrosDesempateIdoso(60)).Value!;
        ProcessoSeletivo processo = ProcessoComCriterios(CriterioSobre(3, "TEM_RENDA"), idoso, CriterioSobre(2, DadoNaoColetado));

        IReadOnlyList<FieldError> recusas = Conferir(processo, Catalogo(DadoDoCatalogo(OrigemDado.Declarado, "CAMPO_FORMULARIO:PROFESSOR_RURAL")));

        recusas.Select(static r => r.Field).Should().Equal("classificacao.criterios[1].parametros.dado", "classificacao.criterios[2].parametros.dado");
        recusas[0].Error.Message.Should().Contain("'PROFESSOR_RURAL'").And.Contain("critério de desempate 2");
        recusas[1].Error.Message.Should().Contain("'TEM_RENDA'").And.Contain("critério de desempate 3");
    }

    [Fact(DisplayName = "O campo da recusa vira o ponteiro do dado do critério na lista de critérios do documento")]
    public void Conferir_CampoDaRecusa_ViraOPonteiroDoDadoNoDocumento()
    {
        ProcessoSeletivo processo = ProcessoComCriterios(CriterioSobre(1, "COR_RACA"), CriterioSobre(2, DadoNaoColetado));

        FieldError recusa = Conferir(processo, Catalogo(DadoDoCatalogo(OrigemDado.Declarado, "CAMPO_FORMULARIO:PROFESSOR_RURAL"))).Should().ContainSingle().Subject;

        PonteiroNoDocumento.Converter(recusa.Field, OrigemNoDocumento.Identidade).Should().Be("/classificacao/criteriosDeDesempate/1/parametros/codigoDoDado");
    }

    [Fact(DisplayName = "Processo sem critério de desempate não tem o que recusar")]
    public void Conferir_SemCriterios_Aceita() =>
        Conferir(ProcessoComCriterios(), Catalogo()).Should().BeEmpty();

    [Fact(DisplayName = "O congelamento devolve a recusa do desempate no campo do critério")]
    public void Congelar_DesempateCitaDadoNaoColetado_RecusaNoCampo()
    {
        ProcessoSeletivo processo = ProcessoComCriterios(CriterioSobre(1, DadoNaoColetado));

        Result<IReadOnlyDictionary<string, MetadadoDadoCongelado>?> resultado = ConferenciaDosDadosAoCongelar.Conferir(
            processo, processo.Declaracao(), Catalogo(DadoDoCatalogo(OrigemDado.Declarado, "CAMPO_FORMULARIO:PROFESSOR_RURAL")), CadastrosDeTeste.Para(processo), NenhumDado);

        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("classificacao.criterios[0].parametros.dado");
    }

    [Fact(DisplayName = "O congelamento aceita o desempate que cita dado coletado")]
    public void Congelar_DesempateCitaDadoColetado_Aceita()
    {
        ProcessoSeletivo processo = ProcessoComCriterios(CriterioSobre(1, "COR_RACA"));

        ConferenciaDosDadosAoCongelar.Conferir(processo, processo.Declaracao(), Catalogo(), CadastrosDeTeste.Para(processo), NenhumDado).IsSuccess.Should().BeTrue();
    }

    private static IReadOnlyList<FieldError> Conferir(ProcessoSeletivo processo, IReadOnlyDictionary<string, DadoCandidatoView> catalogo) =>
        ConferenciaDoDadoDoDesempate.Conferir(processo, catalogo, OrigemNoDocumento.Identidade);

    private static ProcessoSeletivo ProcessoComCriterios(params CriterioDesempate[] criterios)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS Desempate");
        processo.DefinirCriteriosDesempate(criterios).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static CriterioDesempate CriterioSobre(int ordem, string dado) =>
        CriterioDesempate.Criar(
            ordem,
            ReferenciaRegra.De(RegraDeDesempate.CondicaoSobreDado.Codigo(), "v1", ProcessoSeletivoConformeBuilder.HashFixo),
            new ParametrosDesempatePredicadoDado(CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)).Value!;

    private static Dictionary<string, DadoCandidatoView> Catalogo(params DadoCandidatoView[] acrescimos) =>
        CatalogoDoConjuntoBasico.Com(acrescimos).ToDictionary(static f => f.Codigo, StringComparer.Ordinal);

    private static DadoCandidatoView DadoDoCatalogo(OrigemDado origem, string binding) =>
        CatalogoDoConjuntoBasico.Dados[0] with
        {
            Codigo = DadoNaoColetado,
            Dominio = CodigoComRotulo<TipoDoDado>.De(TipoDoDado.SimOuNao),
            Origem = CodigoComRotulo<OrigemDado>.De(origem),
            Cardinalidade = CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico),
            Binding = binding,
            FonteValores = null,
            Formato = null,
        };
}
