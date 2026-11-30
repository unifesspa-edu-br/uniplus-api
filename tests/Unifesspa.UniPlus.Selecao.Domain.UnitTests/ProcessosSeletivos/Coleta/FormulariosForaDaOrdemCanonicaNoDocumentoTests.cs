namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta.DocumentoDaColetaEDasExigenciasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ColetaLidaDeTeste;

/// <summary>
/// O documento traz o formulário de código posterior antes do de código anterior, e os itens fora da ordem deles: toda recusa
/// aponta a posição em que o item veio, e as recusas saem na ordem do documento, e não na ordem do código.
/// </summary>
public sealed class FormulariosForaDaOrdemCanonicaNoDocumentoTests
{
    private static readonly JsonElement Um = JsonSerializer.SerializeToElement(1);

    /// <summary>O item de menor ordem exige a renda, que o formulário só pergunta depois dele, e foi enviado depois dela.</summary>
    private static FormularioNoDocumento ComRegraQueCitaDadoPosterior(int posicao, string codigo, string fase, string citado = Renda, string citante = Escolaridade) =>
        DoFormulario(posicao, codigo, fase).ComItens(
            Item(0, citado, 2),
            Item(1, citante, 1) with { Obrigatoriedade = new("QUANDO", [[new(citado, "MENOR_IGUAL", Um)]]) });

    private static FormularioNoDocumento Zeta(int posicao) =>
        ComRegraQueCitaDadoPosterior(posicao, "ZETA", FaseDeInscricao, TempoDeResidencia, ParticipouDeProgramaSocial);

    private static ConhecimentoDosDados Conhecimento(ConfiguracaoDeclarada configuracao) =>
        ConhecimentoDosDados.Da(configuracao, CatalogoDosDadosCitados.Vazio);

    private static string?[] Ponteiros(IEnumerable<FieldError> causas, ConfiguracaoDeclarada configuracao) =>
        [.. PonteiroNoDocumento.Converter(causas, configuracao.Origem).Select(static causa => causa.Field)];

    [Fact(DisplayName = "O conhecimento dos dados leva a origem da configuração que a leitura montou")]
    public void Conhecimento_LevaAOrigemDaConfiguracao()
    {
        ConfiguracaoDeclarada configuracao = LerConfiguracao(Zeta(0), ComRegraQueCitaDadoPosterior(1, "ALFA", FaseDeInscricao));

        Conhecimento(configuracao).Origem.Should().BeSameAs(configuracao.Origem);
    }

    [Fact(DisplayName = "A regra do formulário que vem em segundo no documento e é o primeiro pelo código aponta o formulário e o item enviados")]
    public void RegraDoItem_ApontaAPosicaoEnviada()
    {
        ConfiguracaoDeclarada configuracao = LerConfiguracao(DoFormulario(0, "ZETA", FaseDeInscricao), ComRegraQueCitaDadoPosterior(1, "ALFA", FaseDeInscricao));

        Ponteiros(ConferenciaDasRegrasDosFormularios.Conferir(Conhecimento(configuracao)), configuracao)
            .Should().Equal("/formularios/1/itens/1/obrigatoriedade/quando/0/0/codigoDoDado");
    }

    [Fact(DisplayName = "As recusas dos formulários saem na ordem do documento, e não na do código, cada uma com a posição enviada")]
    public void RecusasDosFormularios_SaemNaOrdemDoDocumento()
    {
        ConfiguracaoDeclarada configuracao = LerConfiguracao(Zeta(0), ComRegraQueCitaDadoPosterior(1, "ALFA", FaseDeInscricao));

        Ponteiros(ConferenciaDasRegrasDosFormularios.Conferir(Conhecimento(configuracao)), configuracao).Should().Equal(
            "/formularios/0/itens/1/obrigatoriedade/quando/0/0/codigoDoDado",
            "/formularios/1/itens/1/obrigatoriedade/quando/0/0/codigoDoDado");
    }

    [Fact(DisplayName = "A obrigatoriedade recusada no formulário que vem em segundo no documento aponta a posição enviada dele")]
    public void Obrigatoriedade_ApontaAPosicaoEnviada()
    {
        ConfiguracaoDeclarada configuracao = LerConfiguracao(DoFormulario(0, "ZETA", FaseDeResultado), DoFormulario(1, "ALFA", FaseDeInscricao));

        Ponteiros(PendenciasDosFormularios.PendenciasDaInscricao(configuracao), configuracao).Should().Equal("/formularios/1");
    }
}
