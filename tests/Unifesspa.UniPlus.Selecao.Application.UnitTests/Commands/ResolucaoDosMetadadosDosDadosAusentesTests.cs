namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.DadoCitadoDeTeste;

/// <summary>
/// O metadado dos dados citados em condição de gatilho se resolve contra o catálogo: cada dado distinto que o catálogo não tem
/// é uma causa própria, na ordem das condições, e o que o catálogo tem não deixa de resolver por causa do ausente.
/// </summary>
public sealed class ResolucaoDosMetadadosDosDadosAusentesTests
{
    private const string CodigoDoDadoAusente = "ProcessoSeletivo.DadoCongeladoNaoEncontrado";

    [Fact(DisplayName = "Duas condições que citam dados distintos ausentes do catálogo recusam as duas, uma causa por dado, na ordem das condições")]
    public void DoisDadosAusentes_UmaCausaPorDado()
    {
        ProcessoSeletivo processo = ProcessoQueColetaODado(comItemNovo: false, citaDadoAusenteDoCatalogo: true);

        Result<IReadOnlyDictionary<string, MetadadoDadoCongelado>?> resolucao =
            ResolvedorMetadadosDadosCongelados.Resolver(processo, CatalogoComIdade());

        resolucao.Errors.Select(static e => e.Error.Code).Should().Equal(CodigoDoDadoAusente, CodigoDoDadoAusente);
        resolucao.Errors[0].Error.Message.Should().Contain(Dado);
        resolucao.Errors[1].Error.Message.Should().Contain(DadoAusenteDoCatalogo);
    }

    [Fact(DisplayName = "O dado ausente citado em duas condições é uma causa só")]
    public void DadoAusenteCitadoDuasVezes_UmaCausa()
    {
        ProcessoSeletivo processo = ProcessoQueColetaODado(comItemNovo: false, citaDadoAusenteDoCatalogo: true);
        IReadOnlyDictionary<string, DadoCandidatoView> soODadoCitadoPrimeiro = new Dictionary<string, DadoCandidatoView>
        {
            ["MODALIDADE"] = CadastrosVivos.DadosDeModalidade()[0],
            [Dado] = DadoDoCatalogo(TipoDoDado.SimOuNao, "PESSOAL"),
            ["IDADE_NA_DATA_DO_ENVIO"] = CatalogoComIdade()["IDADE_NA_DATA_DO_ENVIO"],
        };

        Result<IReadOnlyDictionary<string, MetadadoDadoCongelado>?> resolucao = ResolvedorMetadadosDadosCongelados.Resolver(processo, soODadoCitadoPrimeiro);

        resolucao.Errors.Select(static e => e.Error.Message).Should().HaveCount(1);
        resolucao.Errors[0].Error.Message.Should().Contain(DadoAusenteDoCatalogo);
    }
    private static Dictionary<string, DadoCandidatoView> CatalogoComIdade() => new(StringComparer.Ordinal)
    {
        ["MODALIDADE"] = CadastrosVivos.DadosDeModalidade()[0],
        ["IDADE_NA_DATA_DO_ENVIO"] = CatalogoDoConjuntoBasico.Dados.Single(static d => d.Codigo == "IDADE_NA_DATA_DO_ENVIO"),
    };
}
