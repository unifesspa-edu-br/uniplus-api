namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class CondicoesComRecusasDistintasTests
{
    [Fact]
    public void Validar_DadoNaoCitavelEOperadorIncompativel_RecusaAmbos()
    {
        DadoCandidato texto = Declarado("TEXTO", TipoDoDado.Texto, FormatoTexto.NomePessoa);
        DadoCandidato pcd = Declarado("PCD", TipoDoDado.SimOuNao);
        DadoCandidato derivado = CriacaoDoDado.CriarDerivadoDoAdministrador(
            new("DERIVADO", "Derivado", "Descrição"), Definicao(TipoDoDado.SimOuNao, null, null)).Value!;
        Result resultado = derivado.DefinirRegrasPadrao([RegraDerivacao.CriarBooleana(Predicado())], new([texto, pcd, derivado], []));
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("regras[0]", DadoCandidatoErrorCodes.RegraCitaDadoNaoCitavel),
            ("regras[0].quando[0][1].operador", PredicadoDnfErrorCodes.OperadorIncompativelComDominio));
    }

    [Fact]
    public void Conferir_DadoNaoCitavelEOperadorIncompativel_RecusaAmbos()
    {
        DadoCandidato texto = Declarado("TEXTO", TipoDoDado.Texto, FormatoTexto.NomePessoa);
        DadoCandidato pcd = Declarado("PCD", TipoDoDado.SimOuNao);
        IReadOnlyList<FieldError> erros = ConferenciaDaRegraDeAplicabilidade.Conferir(Predicado(), null, new([texto, pcd], []));
        erros.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("regraDeAplicabilidade[0][0].dado", ModalidadeErrorCodes.RegraCitaDadoNaoCitavel),
            ("regraDeAplicabilidade[0][1].operador", PredicadoDnfErrorCodes.OperadorIncompativelComDominio));
    }

    private static PredicadoDnf Predicado() => PredicadoDnf.CriarDeCondicoesAgrupadas(
        [(0, CondicaoDnf.Criar("TEXTO", Operador.Igual, JsonSerializer.SerializeToElement("valor")).Value!),
         (0, CondicaoDnf.Criar("PCD", Operador.MaiorIgual, JsonSerializer.SerializeToElement(1)).Value!)]).Value!;

    private static DadoCandidato Declarado(string codigo, TipoDoDado tipo, FormatoTexto? formato = null) =>
        CriacaoDoDado.CriarDoAdministrador(new(codigo, codigo, "Descrição"), Definicao(tipo, QuantidadeDeValores.ValorUnico, formato)).Value!;

    private static DefinicaoDoDado Definicao(TipoDoDado tipo, QuantidadeDeValores? quantidade, FormatoTexto? formato) =>
        new(tipo, quantidade, null, formato, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Sensivel,
            "Finalidade de teste", HipoteseLegalTratamento.CumprimentoObrigacaoLegal);
}
