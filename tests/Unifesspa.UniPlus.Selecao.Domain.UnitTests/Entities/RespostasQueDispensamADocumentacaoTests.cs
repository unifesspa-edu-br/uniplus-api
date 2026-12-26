namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>De uma exigência que não se aplica, quais respostas do formulário decidiram isso.</summary>
public sealed class RespostasQueDispensamADocumentacaoTests
{
    private const string Conta = "TEM_CONTA";
    private const string Declara = "DECLARA_IMPOSTO";
    private const string Modalidade = "MODALIDADE";

    private static readonly HashSet<string> Perguntados = new([Conta, Declara], StringComparer.Ordinal);

    [Fact(DisplayName = "Numa cláusula, todas as respostas que a tornam falsa decidiram, e a que se cumpre não")]
    public void MesmaClausula()
    {
        DocumentoExigido exigencia = Exigencia((0, Conta), (0, Declara));

        exigencia.RespostasQueDispensam(Dados((Conta, false), (Declara, false)), Perguntados).Should().BeEquivalentTo(Conta, Declara);
        exigencia.RespostasQueDispensam(Dados((Conta, true), (Declara, false)), Perguntados).Should().Equal(Declara);
    }

    [Fact(DisplayName = "A cláusula que já é falsa por um dado que o formulário não pergunta não conta")]
    public void FalsaPorOutroMotivo()
    {
        DocumentoExigido exigencia = Exigencia((0, Modalidade), (0, Conta), (1, Declara));

        exigencia.RespostasQueDispensam(Dados((Modalidade, false), (Conta, false), (Declara, false)), Perguntados)
            .Should().Equal(Declara);
    }

    [Fact(DisplayName = "A pergunta que não apareceu para a pessoa não é resposta dela")]
    public void PerguntaQueNaoApareceu()
    {
        Dictionary<string, DadoResolvido> dados = Dados((Declara, false));
        dados[Conta] = DadoResolvido.NaoAplicavel();

        Exigencia((0, Conta), (0, Declara)).RespostasQueDispensam(dados, Perguntados).Should().BeEmpty();
    }

    [Fact(DisplayName = "A exigência de todos não é dispensada por resposta")]
    public void ExigenciaGeral() => DocumentoExigidoDeTeste.Novo().Criar().Value!
        .RespostasQueDispensam(Dados((Conta, false)), Perguntados).Should().BeEmpty();

    private static DocumentoExigido Exigencia(params (int Clausula, string Dado)[] condicoes) => DocumentoExigidoDeTeste.Novo()
        .Condicional([.. condicoes.Select(static c => CondicaoGatilho.Criar(
            c.Clausula, c.Dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)])
        .Criar().Value!;

    private static Dictionary<string, DadoResolvido> Dados(params (string Dado, bool Valor)[] respostas) => respostas.ToDictionary(
        static r => r.Dado, static r => DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(r.Valor)), StringComparer.Ordinal);
}
