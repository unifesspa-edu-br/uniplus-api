namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ApoioDoVeredictoDeSubmissao;

public sealed class MinimoDeEscolhasTests
{
    [Theory]
    [InlineData("[]", Ternario.Verdadeiro, false)]
    [InlineData("[\"A\"]", Ternario.Verdadeiro, true)]
    [InlineData("[\"A\",\"B\"]", Ternario.Verdadeiro, false)]
    [InlineData("[\"A\"]", Ternario.Falso, false)]
    [InlineData("[\"A\"]", Ternario.Indeterminado, false)]
    public void RecusasAbaixoDoMinimo_ListaEVisibilidade_Confere(string json, Ternario visivel, bool recusa)
    {
        JsonElement valor = JsonDocument.Parse(json).RootElement.Clone();
        AvaliacaoItem item = new("DADO", "P", visivel, Ternario.Falso, []);
        AvaliacaoFormulario avaliacao = AvaliacaoCom(new Dictionary<string, DadoResolvido>(), itens: [item]);
        Dictionary<string, DefinicaoDaResposta> definicoes = new Dictionary<string, DefinicaoDaResposta> { ["DADO"] = new(TipoDoValorDeResposta.Opcao, true, false) { PossuiOpcoesDeclaradas = true, QuantidadeMinimaDeEscolhas = 2 } };
        IReadOnlyList<FieldError> erros = Conferir(avaliacao, new Dictionary<string, JsonElement> { ["DADO"] = valor },
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), definicoes);
        erros.Select(e => e.Error.Code).Should().Equal(recusa ? [InscricaoErrorCodes.QuantidadeAbaixoDoMinimo] : []);
    }
    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(2)]
    public void RecusasAbaixoDoMinimo_EnemComUmaEscolha_UsaMinimoUm(int? minimo)
    {
        AvaliacaoItem item = new("EDICOES_DO_ENEM", "P", Ternario.Verdadeiro, Ternario.Verdadeiro, []);
        AvaliacaoFormulario avaliacao = AvaliacaoCom(new Dictionary<string, DadoResolvido>(), itens: [item]);
        Dictionary<string, JsonElement> respostas = new Dictionary<string, JsonElement> { [item.DadoCodigo] = JsonSerializer.SerializeToElement(new[] { "2025" }) };
        Dictionary<string, DefinicaoDaResposta> definicoes = new Dictionary<string, DefinicaoDaResposta> { [item.DadoCodigo] = new(TipoDoValorDeResposta.Opcao, true, false) { PossuiOpcoesDeclaradas = true, QuantidadeMinimaDeEscolhas = minimo } };
        Conferir(avaliacao, respostas,
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), definicoes)
            .Should().BeEmpty();
    }

    [Fact]
    public void Avaliar_ObrigatorioComListaVazia_RecusaSomenteAusencia()
    {
        AvaliacaoItem item = new("DADO", "P", Ternario.Verdadeiro, Ternario.Verdadeiro, []);
        AvaliacaoFormulario avaliacao = AvaliacaoCom(new Dictionary<string, DadoResolvido> { ["DADO"] = DadoResolvido.Indeterminado() }, itens: [item]);
        Dictionary<string, JsonElement> respostas = new Dictionary<string, JsonElement> { ["DADO"] = JsonSerializer.SerializeToElement(Array.Empty<string>()) };
        Dictionary<string, DefinicaoDaResposta> definicoes = new Dictionary<string, DefinicaoDaResposta> { ["DADO"] = new(TipoDoValorDeResposta.Opcao, true, false) { PossuiOpcoesDeclaradas = true, QuantidadeMinimaDeEscolhas = 2 } };
        IEnumerable<FieldError> erros = VeredictoDeSubmissao.Avaliar(avaliacao, SemTermos, SemAceites, DiaDoEnvio)
            .Concat(Conferir(avaliacao, respostas, new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), definicoes));
        erros.Should().ContainSingle(e => e.Error.Code == InscricaoErrorCodes.ItemObrigatorioAusente);
    }
    private static List<FieldError> Conferir(AvaliacaoFormulario avaliacao, IReadOnlyDictionary<string, JsonElement> respostas,
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos, IReadOnlyDictionary<string, DefinicaoDaResposta> definicoes)
    {
        RespostasAdmitidas admitidas = new(definicoes, new HashSet<string>(definicoes.Keys),
            new Dictionary<string, IReadOnlySet<string>>(), new HashSet<Guid>(), new Dictionary<TermoNoFormulario, TermoAdmitido>(), FormulariosDasRespostas.Vazio);
        return PreenchimentoDoCandidato.SemRecusasDeValoresOcultos(PreenchimentoDoCandidato.RecusasDeForma(respostas, grupos, admitidas, envio: true), avaliacao);
    }

}
