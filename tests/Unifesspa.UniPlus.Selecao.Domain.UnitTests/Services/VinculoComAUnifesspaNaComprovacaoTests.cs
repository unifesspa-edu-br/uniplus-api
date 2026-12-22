namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CenariosDeComprovacao;

/// <summary>
/// A exigência condicionada ao vínculo ativo de graduação, que vem do SIGAA: enquanto não se sabe se a pessoa tem o
/// vínculo, a exigência aguarda o dado. O vínculo com outra instituição, que a pessoa responde no formulário, é outra
/// exigência, e uma não muda a outra.
/// </summary>
public sealed class VinculoComAUnifesspaNaComprovacaoTests
{
    private const string ComAUnifesspa = "VINCULO_ATIVO_GRADUACAO_UNIFESSPA";
    private const string ComOutraInstituicao = "VINCULO_COM_OUTRA_INSTITUICAO";

    [Fact(DisplayName = "Sem o valor do vínculo, a exigência aguarda o dado e não é dispensada")]
    public void Resolver_SemValorDoVinculo_AguardaOsDados()
    {
        DocumentoExigido cancelamento = DocumentoCondicional(ComAUnifesspa);

        Situacao(cancelamento, SemDados).Should().Be(StatusResolucaoExigencia.AguardandoDados);
    }

    [Theory(DisplayName = "Com o valor do vínculo, a exigência vale para quem tem vínculo ativo e só para ele")]
    [InlineData(true, StatusResolucaoExigencia.PendenteDeComprovacao)]
    [InlineData(false, StatusResolucaoExigencia.NaoExigida)]
    public void Resolver_ComValorDoVinculo_ExigeDeQuemTemVinculo(bool temVinculo, StatusResolucaoExigencia esperada)
    {
        DocumentoExigido cancelamento = DocumentoCondicional(ComAUnifesspa);

        Situacao(cancelamento, Dados(ComAUnifesspa, temVinculo)).Should().Be(esperada);
    }

    [Theory(DisplayName = "O vínculo com a Unifesspa e o com outra instituição decidem cada um a sua exigência")]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Resolver_ComOsDoisVinculos_CadaExigenciaSegueOSeu(bool comAUnifesspa, bool comOutra)
    {
        DocumentoExigido daUnifesspa = DocumentoCondicional(ComAUnifesspa);
        DocumentoExigido daOutra = DocumentoCondicional(ComOutraInstituicao);
        Dictionary<string, DadoResolvido> dados = Dados(ComAUnifesspa, comAUnifesspa);
        dados[ComOutraInstituicao] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(comOutra));

        ResultadoDaComprovacao resultado = Resolver(
            Regras(RegraDeComprovacao.CriarRegraDeDocumento(daUnifesspa, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(daOutra, 1).Value!), dados).Value!;

        resultado.SituacoesPorExigencia[daUnifesspa.Id].Should().Be(Esperada(comAUnifesspa));
        resultado.SituacoesPorExigencia[daOutra.Id].Should().Be(Esperada(comOutra));
    }

    private static StatusResolucaoExigencia Esperada(bool temVinculo) =>
        temVinculo ? StatusResolucaoExigencia.PendenteDeComprovacao : StatusResolucaoExigencia.NaoExigida;

    private static StatusResolucaoExigencia Situacao(DocumentoExigido documento, IReadOnlyDictionary<string, DadoResolvido> dados) =>
        Resolver(Regras(RegraDeComprovacao.CriarRegraDeDocumento(documento, 0).Value!), dados).Value!.SituacoesPorExigencia[documento.Id];
}
