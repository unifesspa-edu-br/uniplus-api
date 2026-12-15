namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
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
        IReadOnlyList<FieldError> erros = SessaoDaBanca.Criar("PRESENCIAL", new string('a', tamanho), null, "banca de teste").Errors;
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
        IReadOnlyList<FieldError> erros = SessaoDaBanca.Criar("VIDEOCONFERENCIA", null, endereco, "banca de teste").Errors;
        erros.Should().HaveCount(valido ? 0 : 1);
        if (!valido)
            erros[0].Error.Code.Should().Be(BancaErrorCodes.FormaDaSessaoIncoerente);
    }

    [Theory]
    [InlineData("https://")]
    [InlineData("OUTRA")]
    public void Violacoes_FormaOuEnderecoInvalidos_Recusa(string valor)
    {
        Result<SessaoDaBanca> resultado = valor == "https://" ? SessaoDaBanca.Criar("VIDEOCONFERENCIA", null, valor, "banca de teste") : SessaoDaBanca.Criar(valor, null, null, "banca de teste");
        resultado.Errors.Select(erro => erro.Error.Code).Should().Equal(BancaErrorCodes.FormaDaSessaoIncoerente);
    }

    [Fact]
    public void DeclararSessao_EnderecoComMaiusculasEEspacos_NormalizaNasDuasBancas()
    {
        BancaRequerida fase = BancaRequerida.Criar(ChaveLocal.Criar("fase").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista), []);
        BancaDaEtapa etapa = BancaDaEtapa.Criar(ChaveLocal.Criar("etapa").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista));
        SessaoDaBanca? sessao = SessaoDaBanca.Criar("VIDEOCONFERENCIA", null, "  HTTPS://EXEMPLO.TEST/Sala?Chave=A  ", "banca de teste").Value;
        fase.DeclararSessaoELiberacao(sessao, null);
        etapa.DeclararSessaoELiberacao(sessao, null);
        (fase.Sessao?.EnderecoInstitucional).Should().Be("https://exemplo.test/Sala?Chave=A");
        (etapa.Sessao?.EnderecoInstitucional).Should().Be(fase.Sessao?.EnderecoInstitucional);
    }
}
