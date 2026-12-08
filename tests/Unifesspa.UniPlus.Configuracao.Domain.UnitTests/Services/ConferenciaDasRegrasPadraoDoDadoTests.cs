namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class ConferenciaDasRegrasPadraoDoDadoTests
{
    [Fact]
    public void Definir_DadoNaoDerivado_AcumulaCitacaoEEstadoSemAlterar()
    {
        DadoCandidato dado = DadoDeTesteDaAlteracao.Declarado("DADO");
        RegraDerivacao regra = RegraDesconhecida();
        Result resultado = dado.DefinirRegrasPadrao([regra], new CatalogoDeDados([dado], []));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("regras[0].quando[0][0].dado", "PredicadoDnf.DadoDesconhecido"),
            (null, DadoCandidatoErrorCodes.RegrasPadraoSoEmDerivadoPorRegra));
        dado.RegrasPadrao.Should().BeEmpty();
    }

    [Fact]
    public void Conferir_DadoNaoDerivadoSemOutrasRecusas_PreservaEstado()
    {
        DadoCandidato dado = DadoDeTesteDaAlteracao.Declarado("DADO");
        Result resultado = dado.ConferirRegrasPadrao([], new CatalogoDeDados([dado], []));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            (null, DadoCandidatoErrorCodes.RegrasPadraoSoEmDerivadoPorRegra));
        dado.RegrasPadrao.Should().BeEmpty();
    }

    [Fact]
    public void Definir_DuasRegrasComValoresForaDoDominio_RecusaValoresAntesDoVinculo()
    {
        DadoCandidato opcao = DadoDeTesteDaAlteracao.Declarado("OPCAO", TipoDoDado.Opcao, FonteValoresDado.Catalogo);
        opcao.AdicionarValorDominio("A", "A", 0, ativo: true).IsSuccess.Should().BeTrue();
        DadoCandidato inativo = DadoDeTesteDaAlteracao.Declarado("INATIVO");
        inativo.Desativar().IsSuccess.Should().BeTrue();
        DadoCandidato derivado = DadoDeTesteDaAlteracao.Derivado("DERIVADO");
        RegraDerivacao primeira = DadoDeTesteDaAlteracao.Booleana(("OPCAO", "FORA"), ("INATIVO", true));
        RegraDerivacao segunda = DadoDeTesteDaAlteracao.Booleana(("OPCAO", "FORA"));
        Result resultado = derivado.DefinirRegrasPadrao([primeira, segunda], new([opcao, inativo, derivado], []));
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("regras[0].quando[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("regras[1].quando[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("regras[0]", DadoCandidatoErrorCodes.RegraCitaDadoDesativado));
    }

    private static RegraDerivacao RegraDesconhecida()
    {
        CondicaoDnf condicao = CondicaoDnf.Criar("AUSENTE", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, condicao)]).Value!;
        return RegraDerivacao.CriarBooleana(predicado);
    }
}
