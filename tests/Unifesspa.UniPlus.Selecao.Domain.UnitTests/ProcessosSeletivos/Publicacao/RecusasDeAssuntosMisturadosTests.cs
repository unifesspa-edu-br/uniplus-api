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
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoDesempatePorAreaEnem;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosDocumentosExigidosDoProcessoSeletivo;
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
            ("documentosExigidos.exigencias[0]", ProcessoSeletivoErrorCodes.ConformidadeInsuficiente),
            ("coleta.calculosDosDados[0].regras[0].quando[0]", DadoColetadoErrorCodes.PrecondicaoCitaDadoNaoColetado),
            ("fada", ProcessoSeletivoErrorCodes.MunicipioDoFadaReferenciadoPorCondicaoViva),
            ("distribuicaoVagas[0].modalidadeIds[1]", ProcessoSeletivoErrorCodes.RegraIncoerenteComANatureza),
            ("distribuicaoVagas[0].modalidadeIds[2]", ProcessoSeletivoErrorCodes.RegraIncoerenteComANatureza),
            ("distribuicaoVagas[0].modalidadeIds[2]", ProcessoSeletivoErrorCodes.CotaEAcaoAfirmativaDerivaveisJuntas),
            ("classificacao.criterios[0].parametros.areas[0]", DesempatePorAreaEnemErrorCodes.ForaDoQuadro));
    private static ProcessoSeletivo ProcessoComExigencias()
    {
        ProcessoSeletivo processo = ProcessoConforme();
        ApoioDoFadaComMunicipios.PrepararAreaComDoisMunicipios(processo, [ApoioDoDadoDeMunicipioDoFada.Dado(Municipio, 0), Booleano(DadoSensivel, 1)]);
        Guid fase = FaseDoResultado(processo);
        ExigirDocumentos(processo, Exigencia(fase, "DOCUMENTO_A", [DadoDesconhecido], true), Exigencia(fase, "DOCUMENTO_B", [DadoSensivel], false));
        ApoioDoFadaComMunicipios.RetirarMunicipioDaArea(processo, [ApoioDoDadoDeMunicipioDoFada.Dado(Municipio, 0), Booleano(DadoSensivel, 1)]);
        return processo;
    }

    private static DocumentoExigido Exigencia(Guid fase, string tipo, string[] dados, bool condicional) => ApoioDoFadaComMunicipios.DocumentoNaHabilitacao(fase, Guid.Parse("11111111-1111-4111-8111-111111111111"), tipo, "PESSOAL")
        .ComAplicabilidade(new AplicabilidadeDaExigencia(condicional ? Aplicabilidade.Condicional : Aplicabilidade.Geral,
            condicional ? [CondicaoGatilho.Criar(0, Municipio, Operador.Igual, JsonSerializer.SerializeToElement("1505536")).Value!] : []))
        .ComIndeferimento(new IndeferimentoDoDocumento(true, null, condicional ? [] : [BaseLegalResolvida()]))
        .ComDados(dados).Criar().Value!;

    private static ConfiguracaoDeclarada ConfiguracaoComProblemas(ConfiguracaoDeclarada original)
    {
        ConfiguracaoDerivacaoDado derivacao = ConfiguracaoDerivacaoDado.Criar("CALCULO_TESTE", [RegraDerivacaoConfigurada.Criar(0, null,
            [CondicaoRegraDerivacao.Criar(0, DadoCitadoDesconhecido, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!]).Value!]).Value!;
        ColetaDeclarada coleta = ApoioDaColetaComCalculos.ComCalculos(original, derivacao);
        ConfiguracaoDeclarada comOfertas = ApoioDasRecusasDeVagas.ComOfertas(original,
            [Oferta([Ampla(), CotaDaLei("COTA_TESTE", PredicadoDnf.SemClausula), AcaoAfirmativa("ACAO_TESTE", PredicadoDnf.SemClausula)], OfertaCursoDeTeste.Medicina)]);
        AvaliacaoDeclarada avaliacao = new(original.Avaliacao.Etapas, [PorArea(1, "FISICA")], ClassificacaoEnem());
        return comOfertas.ComAvaliacao(avaliacao).ComColeta(coleta);
    }
}
