namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.CenarioDoHandlerDoModelo;
using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport.DeclaracoesDeModeloDeTeste;

public sealed class ProtecaoDaValidadeDaCinTests
{
    [Theory]
    [InlineData("CIN_TEM_DATA_DE_VALIDADE")]
    [InlineData("IDADE_NA_DATA_DO_ENVIO")]
    public async Task Criar_ProtecaoDaValidadePendente_Recusa(string pendente)
    {
        CenarioDoHandlerDoModelo cenario = new();
        DadoCandidato pergunta = Declarado("CIN_TEM_DATA_DE_VALIDADE");
        DadoCandidato idade = IdadeNaDataDoEnvio();
        if (pendente != pergunta.Codigo) Aprovar(pergunta);
        if (pendente != idade.Codigo) Aprovar(idade);
        cenario.Dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([cenario.DataNascimento, pergunta, idade, cenario.Certificado]);
        DadoColetadoInput item = Montar("CERTIFICADO", 2).ExibidoQuando(Quando("IDADE_NA_DATA_DO_ENVIO", 60)).Construir();
        Result<Guid> resultado = await cenario.CriarAsync(Conteudo(Item("DATA_NASCIMENTO", 0, "DATA"), Item(pergunta.Codigo, 1), item));
        resultado.Errors.Should().Contain(e => e.Error.Code == VinculoCatalogoErrorCodes.DadoComProtecaoPendente);
    }

    private static DadoCandidato IdadeNaDataDoEnvio() => CriacaoDoDado.Criar(
        new DescritivoDoDado("IDADE_NA_DATA_DO_ENVIO", "Idade no envio", "Idade no envio."), OrigemDado.Calculado,
        "ATRIBUTO_CANDIDATO:IDADE_NA_DATA_DO_ENVIO",
        new DefinicaoDoDado(TipoDoDado.Numerico, QuantidadeDeValores.ValorUnico, null, null, "INSCRICAO", EscopoDado.Candidato,
            ClassificacaoDeProtecao.Pessoal, Finalidade, Hipotese), sistema: true).Value!;
}
