namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

public sealed class RetiradaDeBancaNaRetificacaoTests
{
    [Fact]
    public async Task Conferir_RetiradaComDesignacao_RecusaSemRecusarAForma()
    {
        CenarioDoCicloNovoNaConferencia cenario = ConferenciaDaRetiradaDeBancaDeTeste.Preparar(false, out _);
        CondicoesConferidas resultado = await ConferenciaDaRetiradaDeBancaDeTeste.ConferirAsync(cenario);
        resultado.Alteracoes.Select(erro => erro.Error.Code).Should().Equal(RetificacaoErrorCodes.BancaComDesignacaoNaoSai);
    }

}
