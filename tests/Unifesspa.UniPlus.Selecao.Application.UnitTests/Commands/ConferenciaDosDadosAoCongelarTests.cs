namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Ao congelar, a conferência dos dados acumula as causas dos gatilhos das exigências, a pendência do grupo e a recusa do
/// dado de elegibilidade, nessa ordem, e não para na primeira.
/// </summary>
public sealed class ConferenciaDosDadosAoCongelarTests
{
    private static readonly IReadOnlySet<string> NenhumDado = new HashSet<string>(StringComparer.Ordinal);

    private static readonly string[] DadosDerivadosPorRegra = ["REGIME_A", "REGIME_B"];

    private static IReadOnlyList<DadoCandidatoView> DadosDoCatalogo { get; } =
    [
        .. CatalogoDoConjuntoBasico.Dados,
        .. CadastrosVivos.DadosDeModalidade(),
        .. DadosDerivadosPorRegra.Select(static codigo => CatalogoDoConjuntoBasico.Dados[0]
            with { Codigo = codigo, Binding = $"REGRA_DE_CALCULO:{codigo}", PontoResolucao = "RESULTADO_FINAL" }),
    ];

    private static DocumentoExigido ExigenciaCitando(Guid faseId, string dado) =>
        DocumentoExigidoDeTeste.Novo()
            .NaFase(faseId)
            .ComTipoDeOrigem(CadastrosVivos.IdentidadeDe("LAUDO_MEDICO"))
            .ComTipo("DECLARACAO", "Declaração", "PESSOAL")
            .Condicional([CondicaoGatilho.Criar(0, dado, Operador.Igual, JsonSerializer.SerializeToElement("AC")).Value!])
            .NoFormulario(PapelDoFormularioDeTeste.Inscricao)
            .Criar().Value!;

    private static ProcessoSeletivo ProcessoComGatilhosEmDadosForaDoProcesso(params string[] dados)
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS Conferência dos dados", out Guid faseId);
        processo.DefinirDocumentosExigidos(
            [.. dados.Select((dado, posicao) => RegraDeComprovacao.CriarRegraDeDocumento(ExigenciaCitando(faseId, dado), posicao).Value!)])
            .IsSuccess.Should().BeTrue();
        return processo;
    }

    private static Result<IReadOnlyDictionary<string, MetadadoDadoCongelado>?> Conferir(ProcessoSeletivo processo) =>
        ConferenciaDosDadosAoCongelar.Conferir(
            processo,
            processo.Declaracao(),
            DadosDoCatalogo.ToDictionary(static dado => dado.Codigo, StringComparer.Ordinal),
            CadastrosDeTeste.Para(processo).ComCatalogoDosDados(CatalogoDosDadosCitadosDoVivo.De(DadosDoCatalogo)), NenhumDado);

    [Fact(DisplayName = "Cada gatilho em dado fora do processo é uma causa, na ordem das exigências")]
    public void GatilhosForaDoProcesso_AcumulamUmaCausaPorExigencia()
    {
        ProcessoSeletivo processo = ProcessoComGatilhosEmDadosForaDoProcesso(DadosDerivadosPorRegra);

        Result<IReadOnlyDictionary<string, MetadadoDadoCongelado>?> resultado = Conferir(processo);

        resultado.Errors.Select(static e => e.Field).Should().Equal(
            "documentosExigidos.exigencias[0].condicoes[0][0].codigoDoDado", "documentosExigidos.exigencias[1].condicoes[0][0].codigoDoDado");
    }

    [Fact(DisplayName = "O gatilho recusado vem antes da recusa do dado de elegibilidade, e as duas aparecem")]
    public void GatilhoEElegibilidade_AparecemJuntosNessaOrdem()
    {
        ProcessoSeletivo processo = ProcessoComGatilhosEmDadosForaDoProcesso("REGIME_A");
        processo.DefinirFada(
            aplica: true,
            ConfiguracaoDoFada.Criar(
                ReferenciaRegra.De(RegraDoFada.Multiplicativo.Codigo(), "v1", new string('a', 64)), 1.20m, null, "CPF",
                new BaseLegalCongelada(Guid.NewGuid(), "PORTARIA_UNIFESSPA_NO_2514_2023", "EDITAL", "Edital nº 1/2026", "Fator de Atenuação das Desigualdades de Acesso", [("1504208", "Marabá", "PA")])).Value!)
            .IsSuccess.Should().BeTrue();

        Result<IReadOnlyDictionary<string, MetadadoDadoCongelado>?> resultado = Conferir(processo);

        resultado.Errors.Select(static e => e.Error.Code).Should().Equal(
            DocumentoExigidoErrorCodes.DadoNaoColetadoPeloProcesso, ProcessoSeletivoErrorCodes.DadoElegibilidadeNaoBooleano);
    }
}
