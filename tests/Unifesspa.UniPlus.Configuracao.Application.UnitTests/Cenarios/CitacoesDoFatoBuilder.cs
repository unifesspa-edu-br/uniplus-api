namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Cenarios;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport.DeclaracoesDeModeloDeTeste;

/// <summary>
/// Monta, pelas fábricas do produto, o que cita os fatos do catálogo: o modelo de formulário de
/// habilitação e a modalidade de ampla concorrência.
/// </summary>
internal static class CitacoesDoFatoBuilder
{
    public const string CodigoDoModelo = "HABILITACAO_MEDICINA";
    public const string CodigoDaModalidade = "PSVR_AMPLA";

    public static ModeloFormulario ModeloComCertificado() =>
        ModeloAtivo(Conteudo([ItemBooleano("CERTIFICADO", 0, "Certificado")]));

    public static ModeloFormulario ModeloInativo() =>
        Modelo(Conteudo([ItemBooleano("CERTIFICADO", 0, "Certificado")]));

    public static ModeloFormulario ModeloComPrecondicaoSobre(string primeiro, string segundo)
    {
        PredicadoDnf precondicao = Predicado(
        [
            (0, Condicao(primeiro, true)),
            (0, Condicao(segundo, "x")),
        ]);

        return ModeloAtivo(Conteudo(
            [ItemBooleano(primeiro, 0), ItemBooleano(segundo, 1), ItemBooleano("CERTIFICADO", 2, "Certificado", precondicao)]));
    }

    public static Modalidade ModalidadeQueCitaOptou() =>
        ModalidadeComRegra(Predicado(
            [(0, Condicao(OpcaoPelasCotasDaLei.Fato, false)), (0, Condicao("OPTOU", true))]));

    public static Modalidade ModalidadeQueCitaDuasVezes() =>
        ModalidadeComRegra(Predicado(
        [
            (0, Condicao(OpcaoPelasCotasDaLei.Fato, false)),
            (0, Condicao("OPTOU", true)),
            (1, Condicao(OpcaoPelasCotasDaLei.Fato, false)),
            (1, Condicao("OPTOU", true)),
        ]));

    private static Modalidade ModalidadeComRegra(PredicadoDnf regra) =>
        Conferido(Modalidade.Criar(CodigoDaModalidade, new DeclaracaoDaModalidade(
            ModalidadesDeTeste.Nome, "Ampla", "ACAO_AFIRMATIVA", "SUPLEMENTAR_AO_TOTAL", null, "DESTINO_UNICO", "AC", null, null, regra, null, null)));

    private static ModeloFormulario ModeloAtivo(ConteudoDoModelo conteudo)
    {
        ModeloFormulario modelo = Modelo(conteudo);
        modelo.Ativar().IsSuccess.Should().BeTrue();
        return modelo;
    }

    private static ModeloFormulario Modelo(ConteudoDoModelo conteudo) =>
        Conferido(ModeloFormulario.Criar(
            CodigoDoModelo, new DescritivoDoModelo("Habilitação Medicina", null, null), DeOutraFaseObrigatoria, conteudo,
            new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal)));

    private static ConteudoDoModelo Conteudo(ItemDoModelo[] itens) =>
        new("Habilitação", PaginasDoModelo(), itens, [], [], []);

    private static PaginaDoModelo[] PaginasDoModelo() =>
    [
        new("DADOS", 0, TipoPaginaFormulario.Secao, null, "Dados", null, null, null),
        new("REVISAO", 1, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite, "Revisão", null, null, null),
    ];

    private static ItemDoModelo ItemBooleano(string fato, int ordem, string? rotulo = null, PredicadoDnf? precondicao = null) =>
        new(
            fato,
            ordem,
            "DADOS",
            new ApresentacaoDoCampo(rotulo ?? fato, TipoDeCampo.SimOuNao),
            null,
            new RegrasDoCampo(precondicao, Obrigatoriedade.Sempre, []));

    private static CondicaoDnf Condicao(string fato, object valor) =>
        Conferido(CondicaoDnf.Criar(fato, Operador.Igual, JsonSerializer.SerializeToElement(valor)));

    private static PredicadoDnf Predicado((int Grupo, CondicaoDnf Condicao)[] condicoes) =>
        Conferido(PredicadoDnf.CriarDeCondicoesAgrupadas(condicoes));

    private static T Conferido<T>(Result<T> resultado)
    {
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!;
    }
}
