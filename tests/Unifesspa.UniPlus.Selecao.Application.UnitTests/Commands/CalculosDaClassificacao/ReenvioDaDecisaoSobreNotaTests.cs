namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CalculosDaClassificacao;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.CalculosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.JulgamentosDeRecurso;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ReenvioDaDecisaoSobreNotaTests
{
    private readonly CenarioDoDefinitivoDaClassificacao _cenario = new();
    private readonly INotasDaDecisaoDeRecurso _repositorio = Substitute.For<INotasDaDecisaoDeRecurso>();
    private readonly IUnitOfWork _unidade = Substitute.For<IUnitOfWork>();
    private readonly IUserContext _usuario = Substitute.For<IUserContext>();

    public ReenvioDaDecisaoSobreNotaTests()
    {
        _usuario.Issuer.Returns("emissor");
        _usuario.UserId.Returns("conta");
    }

    [Fact]
    public async Task Handle_JaAplicada_RegistraUmaVezComAutoria()
    {
        ReenviarDecisaoSobreNotaCommand comando = Comando();
        _repositorio.ObterJulgamentoDaDecisaoAsync(comando.ProcessoSeletivoId, comando.DecisaoId, default).Returns(Guid.NewGuid());
        _repositorio.JaProcessadaAsync(comando.DecisaoId, default).Returns(true);
        Result<ReenvioDaDecisaoSobreNotaDto> resultado = await ExecutarAsync(comando);
        resultado.Value!.Resultado.Codigo.Should().Be("JA_APLICADA");
        _repositorio.Received(1).Adicionar(Arg.Is<ReenvioDaDecisaoSobreNota>(r => r.DecisaoId == comando.DecisaoId
            && r.ReenviadaPorEmissor == "emissor" && r.ReenviadaPorContaId == "conta" && r.ReenviadaEm == CenarioDosProdutosPrevistos.Agora));
        _repositorio.DidNotReceive().Adicionar(Arg.Any<NotasDaDecisaoDeRecurso>(), Arg.Any<DecisaoComNotaProcessada>());
        await _unidade.Received(1).SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Handle_DecisaoDesfavoravel_GravaMarcaEReenvio()
    {
        CenarioDaBancaQueJulga julgamento = new();
        await EventoDaDecisaoSobreNotaTests.PrepararDecisaoAsync(julgamento, SentidoDoMotivo.Desfavoravel);
        ReenviarDecisaoSobreNotaCommand comando = Comando() with { DecisaoId = julgamento.Julgamento.Decisao!.Id };
        _repositorio.ObterJulgamentoDaDecisaoAsync(comando.ProcessoSeletivoId, comando.DecisaoId, default).Returns(julgamento.Julgamento.Id);
        _repositorio.ObterJulgamentoAsync(comando.ProcessoSeletivoId, julgamento.Julgamento.Id, default).Returns(julgamento.Julgamento);
        Result<ReenvioDaDecisaoSobreNotaDto> resultado = await ExecutarAsync(comando);
        resultado.Value!.Resultado.Codigo.Should().Be("APLICADA");
        _repositorio.Received(1).Adicionar(Arg.Any<NotasDaDecisaoDeRecurso>(), Arg.Any<DecisaoComNotaProcessada>());
        _repositorio.Received(1).Adicionar(Arg.Any<ReenvioDaDecisaoSobreNota>());
        await _unidade.Received(1).SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Handle_DecisaoDeOutroProcesso_RecusaSemGravar()
    {
        ReenviarDecisaoSobreNotaCommand comando = Comando();
        Result<ReenvioDaDecisaoSobreNotaDto> resultado = await ExecutarAsync(comando);
        resultado.IsFailure.Should().BeTrue();
        await _repositorio.DidNotReceiveWithAnyArgs().ObterJulgamentoAsync(default, default, default);
        _repositorio.DidNotReceiveWithAnyArgs().Adicionar(default(ReenvioDaDecisaoSobreNota)!);
        await _unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync();
    }

    [Fact]
    public async Task Handle_VersaoAlterada_RecusaAntesDaLeituraDaDecisao()
    {
        ReenviarDecisaoSobreNotaCommand comando = Comando();
        comando = comando with { Item = comando.Item with { VersaoConfiguracaoId = Guid.NewGuid() } };
        Result<ReenvioDaDecisaoSobreNotaDto> resultado = await ExecutarAsync(comando);
        resultado.IsFailure.Should().BeTrue();
        await _repositorio.DidNotReceiveWithAnyArgs().ObterJulgamentoDaDecisaoAsync(default, default, default);
        await _unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync();
    }

    [Fact]
    public async Task Handle_ItemSemDecisao_RecusaAntesDaLeituraDaDecisao()
    {
        ReenviarDecisaoSobreNotaCommand comando = Comando();
        comando = comando with { Item = comando.Item with { ProdutoId = Guid.NewGuid() } };
        Result<ReenvioDaDecisaoSobreNotaDto> resultado = await ExecutarAsync(comando);
        resultado.Error!.Code.Should().Be(CalculoDaClassificacaoErrorCodes.ItemSemDecisaoDeClassificacao);
        await _repositorio.DidNotReceiveWithAnyArgs().ObterJulgamentoDaDecisaoAsync(default, default, default);
        await _unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync();
    }

    [Fact]
    public async Task Handle_FalhaTecnica_RegistraFalhaSemMarcarDecisao()
    {
        ReenviarDecisaoSobreNotaCommand comando = Comando();
        Guid julgamento = Guid.NewGuid();
        _repositorio.ObterJulgamentoDaDecisaoAsync(comando.ProcessoSeletivoId, comando.DecisaoId, default).Returns(julgamento);
        _repositorio.ObterJulgamentoAsync(comando.ProcessoSeletivoId, julgamento, default)
            .ThrowsAsync(new FalhaTecnicaNaAplicacaoDaNotaException(new InvalidOperationException()));
        Result<ReenvioDaDecisaoSobreNotaDto> resultado = await ExecutarAsync(comando);
        resultado.Value!.Resultado.Codigo.Should().Be("FALHOU");
        resultado.Value.Causa!.Codigo.Should().Be("FALHA_TECNICA");
        _repositorio.Received(1).Adicionar(Arg.Any<ReenvioDaDecisaoSobreNota>());
        _repositorio.DidNotReceive().Adicionar(Arg.Any<NotasDaDecisaoDeRecurso>(), Arg.Any<DecisaoComNotaProcessada>());
        await _unidade.Received(1).SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Handle_FalhaNaoTraduzida_PropagaSemSalvar()
    {
        ReenviarDecisaoSobreNotaCommand comando = Comando();
        _repositorio.ObterJulgamentoDaDecisaoAsync(comando.ProcessoSeletivoId, comando.DecisaoId, default).ThrowsAsync(new InvalidOperationException());
        Func<Task> executar = () => ExecutarAsync(comando);
        await executar.Should().ThrowAsync<InvalidOperationException>();
        _repositorio.DidNotReceiveWithAnyArgs().Adicionar(default(ReenvioDaDecisaoSobreNota)!);
        await _unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync();
    }

    [Fact]
    public async Task Handle_Pedido_TravaAntesDeLerConfiguracao()
    {
        ReenviarDecisaoSobreNotaCommand comando = Comando();
        await ExecutarAsync(comando);
        Received.InOrder(() =>
        {
            _ = _cenario.Edital.Processos.TravarSemImpedirLinhasFilhasAsync(comando.ProcessoSeletivoId, default);
            _ = _cenario.Edital.Processos.ObterVersaoVigenteAsync(comando.ProcessoSeletivoId, CenarioDosProdutosPrevistos.Agora, default);
        });
    }

    private ReenviarDecisaoSobreNotaCommand Comando() => new(_cenario.ProcessoId,
        new ItemDaClassificacao(_cenario.Preliminar.Id, _cenario.Edital.VersaoPublicadaId, new UnidadeDaFase(Guid.NewGuid(), Guid.NewGuid())), Guid.NewGuid());

    private Task<Result<ReenvioDaDecisaoSobreNotaDto>> ExecutarAsync(ReenviarDecisaoSobreNotaCommand comando)
    {
        LeituraDoContextoDasNotas leitura = new(_cenario.Configuracoes, Substitute.For<IInscritosDaEdicaoDoEnem>(),
            Substitute.For<ILeitorDaEvidenciaDoRetornoDoInep>(), new(Substitute.For<IAvaliacoesDaEtapaReader>(), Substitute.For<ILeitorDosConflitosDoRetornoDoInep>()));
        AplicacaoDaDecisaoSobreNota aplicacao = new(_cenario.Edital.Processos, _repositorio, leitura);
        ReenvioDaDecisaoSobreNotaDoProcesso servico = new(_cenario.Edital.Processos, _cenario.Configuracoes, _repositorio, aplicacao,
            _unidade, new RelogioFixo(CenarioDosProdutosPrevistos.Agora));
        return ReenviarDecisaoSobreNotaCommandHandler.Handle(comando, servico, _usuario, default);
    }
}
