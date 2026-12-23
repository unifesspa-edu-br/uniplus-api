namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.ApiAcademica;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TokensDeServico;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O que se aceita da resposta e o que deixa o grupo inteiro sem resultado.</summary>
public sealed class RespostaDaConsultaTests
{
    private static readonly VinculosNaoObtidos RespostaInesperada = new(MotivoDaConsultaNaoObtida.RespostaInesperada);

    private static readonly Cpf[] DuasPessoas = [PersonasDeTeste.FernandaDrumond, PersonasDeTeste.KevinCarvalho];

    [Fact]
    public async Task Consultar_RespostasForaDeOrdem_AssociaPelaPosicao()
    {
        using CenarioDaApiAcademica cenario = new(_ => RespostasSimuladas.Json(Resultados("[1,0]", vinculoNaPosicao: 1)));

        ResultadoDaConsultaDoVinculo resultado = await cenario.ConsultarAsync(DuasPessoas);

        IReadOnlyDictionary<Cpf, bool> vinculos = resultado.Should().BeOfType<VinculosObtidos>().Which.PossuiVinculoAtivo;
        vinculos[PersonasDeTeste.FernandaDrumond].Should().BeFalse();
        vinculos[PersonasDeTeste.KevinCarvalho].Should().BeTrue();
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("[0]")]
    [InlineData("[0,0]")]
    [InlineData("[0,1,1]")]
    [InlineData("[0,2]")]
    [InlineData("[-1,0]")]
    [InlineData("[-1,0,1]")]
    [InlineData("[0,1,2]")]
    public async Task Consultar_PosicoesDiferentesDasEnviadas_RecusaOGrupoInteiro(string posicoes)
    {
        using CenarioDaApiAcademica cenario = new(_ => RespostasSimuladas.Json(Resultados(posicoes)));

        ResultadoDaConsultaDoVinculo resultado = await cenario.ConsultarAsync(DuasPessoas);

        resultado.Should().Be(RespostaInesperada);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("<html>")]
    [InlineData("""{"resultados":null}""")]
    [InlineData("""{"resultados":[null]}""")]
    [InlineData("""{"resultados":[{"posicao":0}]}""")]
    [InlineData("""{"resultados":[{"possuiVinculoAtivoDeGraduacao":true}]}""")]
    [InlineData("""{"resultados":[{"posicao":0,"possuiVinculoAtivoDeGraduacao":null}]}""")]
    [InlineData("""{"resultados":[{"posicao":0,"possuiVinculoAtivoDeGraduacao":false},null]}""")]
    [InlineData("""{"resultados":[{"posicao":0,"possuiVinculoAtivoDeGraduacao":true,"possuiVinculoAtivoDeGraduacao":false}]}""")]
    [InlineData("""{"resultados":[{"posicao":0,"posicao":0,"possuiVinculoAtivoDeGraduacao":false}]}""")]
    [InlineData("""{"resultados":[{"posicao":0,"possuiVinculoAtivoDeGraduacao":true}],"resultados":[{"posicao":0,"possuiVinculoAtivoDeGraduacao":false}]}""")]
    public async Task Consultar_CorpoForaDoContrato_NuncaViraFaltaDeVinculo(string corpo)
    {
        using CenarioDaApiAcademica cenario = new(_ => RespostasSimuladas.Json(corpo));

        ResultadoDaConsultaDoVinculo resultado = await cenario.ConsultarUmaPessoaAsync();

        resultado.Should().Be(RespostaInesperada);
        cenario.Consultas.Should().ContainSingle();
    }

    [Theory]
    [InlineData(HttpStatusCode.NoContent)]
    [InlineData(HttpStatusCode.Redirect)]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.NotAcceptable)]
    [InlineData(HttpStatusCode.RequestTimeout)]
    [InlineData(HttpStatusCode.RequestEntityTooLarge)]
    [InlineData(HttpStatusCode.UnsupportedMediaType)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task Consultar_OutroStatus_RespostaInesperadaSemRepetir(HttpStatusCode status)
    {
        using CenarioDaApiAcademica cenario = new(_ => new HttpResponseMessage(status));

        ResultadoDaConsultaDoVinculo resultado = await cenario.ConsultarUmaPessoaAsync();

        resultado.Should().Be(RespostaInesperada);
        cenario.Consultas.Should().ContainSingle();
    }

    [Fact]
    public async Task Consultar_RespostaDeErro_NaoLeOCorpo()
    {
        bool lido = false;
        using CenarioDaApiAcademica cenario = new(_ => new HttpResponseMessage(HttpStatusCode.UnprocessableEntity)
        {
            Content = new CorpoObservado(_ =>
            {
                lido = true;
                return Task.CompletedTask;
            }),
        });

        await cenario.ConsultarUmaPessoaAsync();

        lido.Should().BeFalse();
    }

    [Fact]
    public async Task Consultar_CpfRepetido_EnviaUmaVezSo()
    {
        using CenarioDaApiAcademica cenario = new(_ => CenarioDaApiAcademica.NinguemComVinculo());
        Cpf[] repetidos = [.. Enumerable.Repeat(PersonasDeTeste.FernandaDrumond, IConsultaDoVinculoAtivo.MaximoDeCpfs)];

        ResultadoDaConsultaDoVinculo resultado = await cenario.ConsultarAsync(repetidos);

        resultado.Should().BeOfType<VinculosObtidos>().Which.PossuiVinculoAtivo.Should().ContainSingle();
        cenario.Consultas.Should().ContainSingle().Which.Corpo.Should().Be("""{"cpfs":["69959836371"]}""");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(IConsultaDoVinculoAtivo.MaximoDeCpfs + 1)]
    public async Task Consultar_QuantidadeForaDoLimite_EErroDeQuemChama(int quantidade)
    {
        using CenarioDaApiAcademica cenario = new(_ => CenarioDaApiAcademica.NinguemComVinculo());
        Cpf[] cpfs = [.. Enumerable.Repeat(PersonasDeTeste.FernandaDrumond, quantidade)];

        Func<Task> consultar = () => cenario.ConsultarAsync(cpfs);

        await consultar.Should().ThrowAsync<ArgumentException>().WithParameterName("cpfs");
        cenario.Rede.Recebidas.Should().BeEmpty();
    }

    private static string Resultados(string posicoes, int? vinculoNaPosicao = null) =>
        $$"""{"resultados":[{{string.Join(',', posicoes.Trim('[', ']').Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(posicao => Resultado(posicao, posicao == $"{vinculoNaPosicao}")))}}]}""";

    private static string Resultado(string posicao, bool possuiVinculo) =>
        $$"""{"posicao":{{posicao}},"possuiVinculoAtivoDeGraduacao":{{(possuiVinculo ? "true" : "false")}}}""";
}
