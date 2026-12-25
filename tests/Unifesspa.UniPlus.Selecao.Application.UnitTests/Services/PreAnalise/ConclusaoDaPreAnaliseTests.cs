namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PreAnalise;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConclusaoDaPreAnaliseTests : CenarioDaPreAnaliseDoCadastro
{
    [Fact]
    public async Task Concluir_PedidoEmFormularioAberto_GravaOPedidoEApagaORascunho()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddDays(5));

        PreAnaliseConcluidaDto concluida = (await ConcluirAsync(Pedido())).Value!;

        (concluida.Situacao, concluida.RegistradoEm).Should().Be(("CONCLUIDA", CenarioDoParecerDeTeste.Instante));
        concluida.PedidosNaoEntregues.Should().BeEmpty();
        _gravada!.Pedidos.Should().ContainSingle();
        _gravada.ComprovantesConferidos.Should().BeEquivalentTo([.. _cenario.ComprovantesLidos, _comprovanteDoFormulario]);
        _cenario.Avaliacao.SituacaoDaPreAnalise.Should().Be(SituacaoDaPreAnalise.Concluida);
        await _cenario.Rascunhos.Received(1).ApagarDaAvaliacaoAsync(_cenario.Avaliacao.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Concluir_PedidoDeFormularioComPrazoEncerrado_NaoOEntregaEInforma()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddHours(-1));

        PreAnaliseConcluidaDto concluida = (await ConcluirAsync(Pedido())).Value!;

        concluida.PedidosNaoEntregues.Should().Equal(new PedidoNaoEntregueDto(null, NomeDaMae, null, Formulario, "PRAZO_ENCERRADO"));
        _gravada!.Pedidos.Should().BeEmpty();
    }

    [Fact]
    public async Task Concluir_RascunhoSalvoPorOutraAba_RecusaSemGravar()
    {
        SalvarRascunhoPorOutraAba();

        Result<PreAnaliseConcluidaDto> recusada = await ConcluirAsync(versaoDasMarcacoes: "2");

        recusada.Error!.Code.Should().Be(ConferenciaDaBancaErrorCodes.AlteradaEmOutraAba);
        _gravada.Should().BeNull();
    }

    [Fact]
    public async Task Concluir_CadastroJaConcluido_Recusa()
    {
        await ConcluirAsync();

        Result<PreAnaliseConcluidaDto> repetida = await ConcluirAsync();

        repetida.Errors.Select(static erro => erro.Error.Code).Should().Equal(PreAnaliseErrorCodes.JaConcluida);
    }

    [Fact]
    public async Task Concluir_PedidoSemMotivo_RecusaNoCampoSemGravar()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddDays(5));

        Result<PreAnaliseConcluidaDto> recusada = await ConcluirAsync(Pedido() with { MotivoId = null });

        recusada.Errors.Should().ContainSingle().Which.Field.Should().Be("pedidos[0].motivoId");
        _gravada.Should().BeNull();
        await _cenario.Cifrador.DidNotReceiveWithAnyArgs().CifrarAsync(default(ConteudoDasMarcacoes)!, default);
    }

    [Fact]
    public async Task Concluir_ComPedido_CifraTudoAntesDasTravas()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddDays(5));
        List<string> passos = [];
        DuranteACifra(() => passos.Add("cifra das marcações"));
        _cenario.Cifrador.CifrarAsync(Arg.Any<ConteudoDoItemDoPedido>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            passos.Add("cifra do pedido");
            return ConteudoCifradoDoParecer.Reidratar([4]);
        });
        _cenario.Processos.When(processos => processos.TravarParaLeituraAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()))
            .Do(_ => passos.Add("trava"));

        await ConcluirAsync(Pedido());

        passos.Should().Equal("cifra das marcações", "cifra do pedido", "trava");
    }

    [Fact]
    public async Task Concluir_CadastroJaConcluidoEPedidoSemMotivo_RecusaSoPeloEstado()
    {
        await ConcluirAsync();

        Result<PreAnaliseConcluidaDto> repetida = await ConcluirAsync(Pedido() with { MotivoId = null });

        repetida.Errors.Select(static erro => erro.Error.Code).Should().Equal(PreAnaliseErrorCodes.JaConcluida);
    }

    [Theory]
    [InlineData("envio", AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou)]
    [InlineData("avaliação", AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou)]
    [InlineData("rascunho", ConferenciaDaBancaErrorCodes.AlteradaEmOutraAba)]
    public async Task Concluir_CadastroAlteradoDuranteACifra_RecusaSemGravar(string alterado, string codigo)
    {
        DuranteACifra(() => Alterar(alterado));

        Result<PreAnaliseConcluidaDto> recusada = await ConcluirAsync();

        recusada.Error!.Code.Should().Be(codigo);
        _gravada.Should().BeNull();
    }

    [Fact]
    public async Task Concluir_PrazoEncerradoDuranteACifra_NaoEntregaOPedido()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddSeconds(-1));
        RelogioDeInstantes relogio = new(CenarioDoParecerDeTeste.Instante.AddSeconds(-2), CenarioDoParecerDeTeste.Instante);

        PreAnaliseConcluidaDto concluida = (await ConcluirNoRelogioAsync(relogio, Pedido())).Value!;

        concluida.PedidosNaoEntregues.Should().Equal(new PedidoNaoEntregueDto(null, NomeDaMae, null, Formulario, "PRAZO_ENCERRADO"));
        _gravada!.Pedidos.Should().BeEmpty();
    }

    [Fact]
    public async Task Concluir_PrazoReabertoDuranteACifra_RecusaSemGravar()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddSeconds(1));
        RelogioDeInstantes relogio = new(CenarioDoParecerDeTeste.Instante.AddSeconds(2), CenarioDoParecerDeTeste.Instante);

        Result<PreAnaliseConcluidaDto> recusada = await ConcluirNoRelogioAsync(relogio, Pedido());

        recusada.Error!.Code.Should().Be(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou);
        _gravada.Should().BeNull();
    }

    [Fact]
    public async Task Concluir_ConflitoAoSalvar_DevolveAPrecondicaoEDescartaOQueNaoSalvou()
    {
        _cenario.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new DbUpdateConcurrencyException("xmin"));

        Result<PreAnaliseConcluidaDto> recusada = await ConcluirAsync();

        recusada.Error!.Code.Should().Be(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou);
        _cenario.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
        await _cenario.Rascunhos.DidNotReceiveWithAnyArgs().ApagarDaAvaliacaoAsync(default, default);
    }

    [Fact]
    public async Task Concluir_PedidoDeDocumento_ResumeOConjuntoRegistradoComoLido()
    {
        PublicarFormulario(CenarioDoParecerDeTeste.Instante.AddDays(5));
        DocumentoExigido identidade = DocumentoDoFormulario();
        _documentos = [Entregue(identidade)];
        IReadOnlyList<DocumentoLidoNaPreAnalise> lidos = [];
        string? resumido = null;
        _cenario.Cifrador.CifrarAsync(Arg.Do<IReadOnlyList<DocumentoLidoNaPreAnalise>>(d => lidos = d), Arg.Any<CancellationToken>()).Returns([]);
        _cenario.Cifrador.ResumirAsync(Arg.Any<Guid>(), Arg.Do<string?>(c => resumido = c), Arg.Any<CancellationToken>()).Returns([5]);

        (await ConcluirAsync(new PedidoInformado(new(identidade.Id, null, null), Motivo, "Ilegível."))).IsSuccess.Should().BeTrue();

        lidos.Should().ContainSingle().Which.Arquivos.Sha256DoConjunto.Should().Be(resumido);
    }
}
