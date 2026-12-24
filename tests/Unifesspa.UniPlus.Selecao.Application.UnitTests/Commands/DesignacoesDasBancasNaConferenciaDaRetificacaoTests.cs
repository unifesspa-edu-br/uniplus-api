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

    [Fact(DisplayName = "A designação da banca cadastrada ao lado da retirada é lida e recusa a retificação, sem recusar a origem")]
    public async Task Conferir_CadastradaComDesignacao_Recusa()
    {
        CenarioDoCicloNovoNaConferencia cenario = ConferenciaDaRetiradaDeBancaDeTeste.Preparar(true, out BancaRequerida banca);
        IdentidadeDaBanca cadastrada = CadastradaAoLadoDe(banca, cenario.Processo);
        cenario.Servicos.ComposicaoDasBancas.ResumirAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, ResumoDaComposicaoDaBanca> { [cadastrada.Id] = new(true, true, 0, 0) });

        Guid[] esperadas = [.. cenario.FaseDaBase.BancasRequeridas.Select(static daFase => daFase.Id), cadastrada.Id];

        CondicoesConferidas resultado = await ConferenciaDaRetiradaDeBancaDeTeste.ConferirAsync(cenario, cadastrada);

        resultado.Alteracoes.Where(static erro => erro.Error.Code == RetificacaoErrorCodes.BancaComDesignacaoNaoSai)
            .Should().ContainSingle().Which.Error.Message.Should().StartWith("A banca que a unidade cadastrou ao lado");
        await cenario.Servicos.ComposicaoDasBancas.Received(1).ResumirAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(esperadas)), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Conferir_BancaRetiradaComAto_RecusaNoPonteiroDaLista()
    {
        CenarioDoCicloNovoNaConferencia cenario = ConferenciaDaRetiradaDeBancaDeTeste.Preparar(false, out BancaRequerida banca);
        cenario.Servicos.ComposicaoDasBancas.ResumirAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, ResumoDaComposicaoDaBanca>());
        cenario.Servicos.AtosDasBancas.LerAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new AtosDasBancas(new HashSet<Guid> { banca.Id }, new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>()));
        CondicoesConferidas resultado = await ConferenciaDaRetiradaDeBancaDeTeste.ConferirAsync(cenario);
        resultado.Alteracoes.Should().Contain(erro => erro.Error.Code == RetificacaoErrorCodes.BancaComAtoPraticadoNaoSai
            && erro.Field == "/cronograma/fases/0/bancasRequeridas");
    }

    [Fact]
    public async Task LerAsync_ComBancas_RetornaAtosInformadosPelaPorta()
    {
        CenarioDoCicloNovoNaConferencia cenario = ConferenciaDaRetiradaDeBancaDeTeste.Preparar(false, out BancaRequerida banca);
        Guid[] bancas = [banca.Id];
        AtosDasBancas atos = new(new HashSet<Guid> { banca.Id }, new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>());
        cenario.Servicos.AtosDasBancas.LerAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(atos);
        DadosDaExecucao dados = await cenario.Servicos.DadosDaExecucao().LerAsync(cenario.Processo.Id,
            cenario.OrigemCom().Base.VersaoReidratada.Value!.Configuracao, DateTimeOffset.UtcNow, bancas, CancellationToken.None);
        dados.AtosDasBancas.Should().BeSameAs(atos);
        await cenario.Servicos.AtosDasBancas.Received(1).LerAsync(cenario.Processo.Id, bancas, CancellationToken.None);
    }

    private static IdentidadeDaBanca CadastradaAoLadoDe(BancaRequerida banca, ProcessoSeletivo processo)
    {
        IdentidadeDaBanca origem = IdentidadesDasBancasDeTeste.Da(banca);
        ((IParteDoProcesso)origem).VincularProcesso(processo.Id);
        return IdentidadeDaBanca.CadastrarAoLadoDe(origem);
    }
}
