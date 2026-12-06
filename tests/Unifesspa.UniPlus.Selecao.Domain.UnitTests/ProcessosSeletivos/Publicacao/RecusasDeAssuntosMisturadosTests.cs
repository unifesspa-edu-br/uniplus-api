namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Publicacao;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioConformidadePublicabilidadeEstrutural;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosDocumentosExigidosDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoDesempatePorAreaEnem;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados.ApoioDasModalidadesOfertadas;

public sealed class RecusasDeAssuntosMisturadosTests
{
    private const string DadoDesconhecido = "DADO_DESCONHECIDO_IDENTIFICAVEL";
    private const string DadoCitadoDesconhecido = "CITACAO_DESCONHECIDA_IDENTIFICAVEL";
    private const string DadoSensivel = "DADO_SENSIVEL_TESTE";
    private const string Municipio = "MUNICIPIO_TESTE";

    [Fact]
    public void Causas_AssuntosMisturados_DevolveSequenciaCompletaSemValoresDesconhecidos()
    {
        ProcessoSeletivo processo = ProcessoComExigencias();
        ConfiguracaoDeclarada configuracao = ConfiguracaoComProblemas(processo.Declaracao());
        ProtecaoVigenteDasExigencias protecao = new(new Dictionary<string, ClassificacaoDeProtecao> { [DadoSensivel] = ClassificacaoDeProtecao.Sensivel },
            new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid>());
        IReadOnlyList<FieldError> causas = CondicoesParaRegistrarConfiguracao.Causas(configuracao, CadastrosDeTeste.Com(protecao: protecao));
        ConferirSequencia(causas);
        causas.Should().OnlyContain(c => !c.Error.Message.Contains(DadoDesconhecido, StringComparison.Ordinal)
            && !c.Error.Message.Contains(DadoCitadoDesconhecido, StringComparison.Ordinal));
    }

    private static void ConferirSequencia(IReadOnlyList<FieldError> causas) =>
        causas.Select(c => (c.Field, c.Error.Code)).Should().Equal(
            ("documentosExigidos.exigencias[0].dadosComprovados[0]", DocumentoExigido.DadoComprovadoForaDoProcesso),
            ("documentosExigidos.exigencias[1]", ProcessoSeletivoErrorCodes.ExigenciaMenosProtegidaQueDadoComprovado),
            ("documentosExigidos.exigencias[0]", "ProcessoSeletivo.ConformidadeInsuficiente"),
            ("coleta.calculosDosDados[0].regras[0].quando[0]", DadoColetadoErrorCodes.PrecondicaoCitaDadoNaoColetado),
            ("fada", "ProcessoSeletivo.MunicipioDoFadaReferenciadoPorCondicaoViva"),
            ("distribuicaoVagas[0].modalidadeIds[1]", ProcessoSeletivoErrorCodes.RegraIncoerenteComANatureza),
            ("distribuicaoVagas[0].modalidadeIds[2]", ProcessoSeletivoErrorCodes.RegraIncoerenteComANatureza),
            ("distribuicaoVagas[0].modalidadeIds[2]", ProcessoSeletivoErrorCodes.CotaEAcaoAfirmativaDerivaveisJuntas),
            ("classificacao.criterios[0].parametros.areas[0]", DesempatePorAreaEnemErrorCodes.ForaDoQuadro));
    private static ProcessoSeletivo ProcessoComExigencias()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        processo.DefinirFada(true, Fada(true)).IsSuccess.Should().BeTrue();
        processo.DefinirItensNaFaseDaImportacao([DadoMunicipio(), Booleano(DadoSensivel, 1)]).IsSuccess.Should().BeTrue();
        Guid fase = FaseDoResultado(processo);
        ExigirDocumentos(processo, Exigencia(fase, "DOCUMENTO_A", [DadoDesconhecido], true), Exigencia(fase, "DOCUMENTO_B", [DadoSensivel], false));
        processo.DefinirItensNaFaseDaImportacao([]).IsSuccess.Should().BeTrue();
        processo.DefinirFada(true, Fada(false)).IsSuccess.Should().BeTrue();
        processo.DefinirItensNaFaseDaImportacao([DadoMunicipio(), Booleano(DadoSensivel, 1)]).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static DocumentoExigido Exigencia(Guid fase, string tipo, string[] dados, bool condicional) => new DocumentoExigidoBuilder()
        .ComTipo(new CopiaDoTipoDeDocumento(Guid.Parse("11111111-1111-4111-8111-111111111111"), tipo, tipo, "PESSOAL", ProtecaoDoDocumentoDeTeste.Pessoal))
        .ComMomento(new MomentoDaExigencia(fase, null, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao)))
        .ComAplicabilidade(new AplicabilidadeDaExigencia(condicional ? Aplicabilidade.Condicional : Aplicabilidade.Geral,
            condicional ? [CondicaoGatilho.Criar(0, Municipio, Operador.Igual, JsonSerializer.SerializeToElement("1505536")).Value!] : []))
        .ComIndeferimento(new IndeferimentoDoDocumento(true, null, condicional ? [] : [BaseLegalResolvida()]))
        .ComRequisitos(new RequisitosDoDocumento(FormatosPermitidos.Criar(true, null).Value!, null, null, null, null))
        .ComDados(dados).Criar().Value!;

    private static DadoColetado DadoMunicipio() => DadoColetadoDeTeste.Coletando(Municipio, 0).ComRotulo("Município")
        .DoTipo(TipoDeCampo.EscolhaUnica).ComObrigatoriedade(Obrigatoriedade.Sempre).ComOrigem(OrigemValoresColeta.MunicipiosDoFada).Construir();

    private static ConfiguracaoDoFada Fada(bool incluiMunicipio) => ConfiguracaoDoFada.Criar(
        ReferenciaRegra.De(RegraDoFada.Multiplicativo.Codigo(), "v1", new string('a', 64)), 1.20m, null, null,
        new BaseLegalCongelada(Guid.NewGuid(), "BASE", "PORTARIA", "Portaria", "Base", incluiMunicipio
            ? [("1504208", "Marabá", "PA"), ("1505536", "Parauapebas", "PA")] : [("1504208", "Marabá", "PA")])).Value!;

    private static ConfiguracaoDeclarada ConfiguracaoComProblemas(ConfiguracaoDeclarada original)
    {
        ConfiguracaoDerivacaoDado derivacao = ConfiguracaoDerivacaoDado.Criar("CALCULO_TESTE", [RegraDerivacaoConfigurada.Criar(0, null,
            [CondicaoRegraDerivacao.Criar(0, DadoCitadoDesconhecido, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!]).Value!]).Value!;
        ColetaDeclarada coleta = new(original.Coleta.Campos, original.Coleta.GruposColetados, original.Coleta.Formularios,
            original.Coleta.TermosExigidos, original.Coleta.OpcoesDeclaradas, [derivacao], original.Coleta.ReferenciaTemporalDados);
        VagasDeclaradas vagas = new([Oferta([Ampla(), CotaDaLei("COTA_TESTE", PredicadoDnf.SemClausula), AcaoAfirmativa("ACAO_TESTE", PredicadoDnf.SemClausula)], OfertaCursoDeTeste.Medicina)],
            original.Vagas.OpcoesDeCurso, original.Vagas.AplicaFada, original.Vagas.Fada, original.Vagas.Cascata, original.Vagas.AtendimentoEspecializado);
        AvaliacaoDeclarada avaliacao = new(original.Avaliacao.Etapas, [PorArea(1, "FISICA")], ClassificacaoEnem());
        return original.ComAvaliacao(avaliacao).ComVagas(vagas).ComColeta(coleta);
    }
}
