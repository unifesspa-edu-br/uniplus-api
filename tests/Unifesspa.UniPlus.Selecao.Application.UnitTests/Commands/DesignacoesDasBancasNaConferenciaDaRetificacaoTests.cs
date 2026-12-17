namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

public sealed class DesignacoesDasBancasNaConferenciaDaRetificacaoTests
{
    [Fact]
    public async Task Conferir_BancaDaVersaoBaseComDesignacao_RecusaNoPonteiroDaLista()
    {
        CenarioDoCicloNovoNaConferencia cenario = ConferenciaDaRetiradaDeBancaDeTeste.Preparar(true, out BancaRequerida banca);
        CondicoesConferidas resultado = await ConferenciaDaRetiradaDeBancaDeTeste.ConferirAsync(cenario);
        resultado.Alteracoes.Should().Contain(erro => erro.Error.Code == RetificacaoErrorCodes.BancaComDesignacaoNaoSai
            && erro.Field == "/cronograma/fases/0/bancasRequeridas" && erro.Error.Message.Contains(banca.Chave.Valor));
        await cenario.Servicos.ComposicaoDasBancas.Received(1).ResumirAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(banca.Id)), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

}
