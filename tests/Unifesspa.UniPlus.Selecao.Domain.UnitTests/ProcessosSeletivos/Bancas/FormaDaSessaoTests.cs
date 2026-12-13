namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;
using Xunit;

public sealed class FormaDaSessaoTests
{
    [Theory]
    [InlineData(300, true)]
    [InlineData(301, false)]
    public void Violacoes_TamanhoDoLocal_RespeitaLimite(int tamanho, bool valido)
    {
        IReadOnlyList<FieldError> erros = DeclaracoesDaSessaoEDaLiberacao.Violacoes(new("PRESENCIAL", new string('a', tamanho), null), null, "banca");
        erros.Should().HaveCount(valido ? 0 : 1);
        if (!valido)
            erros[0].Error.Code.Should().Be(BancaErrorCodes.FormaDaSessaoIncoerente);
    }

    [Theory]
    [InlineData(2048, true)]
    [InlineData(2049, false)]
    public void Violacoes_TamanhoDoEndereco_RespeitaLimite(int tamanho, bool valido)
    {
        const string inicio = "https://exemplo.test/";
        string endereco = inicio + new string('a', tamanho - inicio.Length);
        IReadOnlyList<FieldError> erros = DeclaracoesDaSessaoEDaLiberacao.Violacoes(new("VIDEOCONFERENCIA", null, endereco), null, "banca");
        erros.Should().HaveCount(valido ? 0 : 1);
        if (!valido)
            erros[0].Error.Code.Should().Be(BancaErrorCodes.FormaDaSessaoIncoerente);
    }

    [Theory]
    [InlineData("https://")]
    [InlineData("OUTRA")]
    public void Violacoes_FormaOuEnderecoInvalidos_Recusa(string valor)
    {
        FormaDaSessaoDeclarada sessao = valor == "https://" ? new FormaDaSessaoDeclarada("VIDEOCONFERENCIA", null, valor) : new(valor, null, null);
        DeclaracoesDaSessaoEDaLiberacao.Violacoes(sessao, null, "banca")
            .Select(erro => erro.Error.Code).Should().Equal(BancaErrorCodes.FormaDaSessaoIncoerente);
    }

    [Fact]
    public void DeclararSessao_EnderecoComMaiusculasEEspacos_NormalizaNasDuasBancas()
    {
        BancaRequerida fase = BancaRequerida.Criar(ChaveLocal.Criar("fase").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista), []);
        BancaDaEtapa etapa = BancaDaEtapa.Criar(ChaveLocal.Criar("etapa").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista));
        FormaDaSessaoDeclarada sessao = new("VIDEOCONFERENCIA", null, "  HTTPS://EXEMPLO.TEST/Sala?Chave=A  ");
        fase.DeclararSessaoELiberacao(sessao, null, "banca").Should().BeEmpty();
        etapa.DeclararSessaoELiberacao(sessao, null, "banca").Should().BeEmpty();
        fase.EnderecoInstitucionalDaSessao.Should().Be("https://exemplo.test/Sala?Chave=A");
        etapa.EnderecoInstitucionalDaSessao.Should().Be(fase.EnderecoInstitucionalDaSessao);
    }
}
