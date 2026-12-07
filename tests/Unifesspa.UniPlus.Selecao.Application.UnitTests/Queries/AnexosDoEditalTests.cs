namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosAPublicar;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.AnexosDoEdital;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AnexosDoEditalTests
{
    private readonly IDocumentoAPublicarRepository _documentos = Substitute.For<IDocumentoAPublicarRepository>();
    private readonly IRascunhoDeProcessoSeletivoRepository _rascunhos = Substitute.For<IRascunhoDeProcessoSeletivoRepository>();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IUnitOfWork _unidade = Substitute.For<IUnitOfWork>();
    private readonly IUnidadeDonaDoProcesso _donos = Substitute.For<IUnidadeDonaDoProcesso>();
    private readonly Guid _processoId = Guid.NewGuid();

    [Fact]
    public async Task Handle_ConsultaSemAnexos_DevolveListaVazia()
    {
        _donos.DoProcessoAsync(_processoId, Arg.Any<CancellationToken>()).Returns(Guid.NewGuid());
        Result<AnexosDoEditalResult> resultado = await ListarAsync();
        resultado.Value!.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ConsultaComApresentacaoEArquivo_ProjetaOrdemENomes()
    {
        DocumentoAPublicar primeiro = Criar();
        DocumentoAPublicar segundo = Criar();
        primeiro.DefinirApresentacaoNoEdital(0, "Escolhido");
        _donos.DoProcessoAsync(_processoId, Arg.Any<CancellationToken>()).Returns(Guid.NewGuid());
        _documentos.ListarAnexosNaoPublicadosAsync(_processoId, Arg.Any<CancellationToken>()).Returns([primeiro, segundo]);
        Result<AnexosDoEditalResult> resultado = await ListarAsync();
        resultado.Value!.Items.Select(item => item.Nome).Should().Equal("Escolhido.pdf", segundo.NomeArquivo);
        resultado.Value.Items.Select(item => item.Ordem).Should().Equal(1, 2);
    }

    [Fact]
    public async Task Handle_AnexoRemovido_PreservaNomesEOrdemDosRestantes()
    {
        DocumentoAPublicar primeiro = Criar();
        DocumentoAPublicar terceiro = Criar();
        primeiro.DefinirApresentacaoNoEdital(0, "Primeiro");
        terceiro.DefinirApresentacaoNoEdital(2, "Terceiro");
        _donos.DoProcessoAsync(_processoId, Arg.Any<CancellationToken>()).Returns(Guid.NewGuid());
        _documentos.ListarAnexosNaoPublicadosAsync(_processoId, Arg.Any<CancellationToken>()).Returns([primeiro, terceiro]);
        Result<AnexosDoEditalResult> resultado = await ListarAsync();
        resultado.Value!.Items.Select(item => item.DocumentoId).Should().Equal(primeiro.Id, terceiro.Id);
        resultado.Value.Items.Select(item => item.Nome).Should().Equal("Primeiro.pdf", "Terceiro.pdf");
        resultado.Value.Items.Select(item => item.Ordem).Should().Equal(1, 2);
    }

    [Fact]
    public async Task Handle_ProcessoInexistente_RecusaAntesDeLerAnexos()
    {
        Result<AnexosDoEditalResult> resultado = await DefinirAsync([]);
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
        await _documentos.DidNotReceive().ListarAnexosNaoPublicadosAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_PedidoValido_GuardaEDevolveNaOrdem()
    {
        PrepararProcesso();
        DocumentoAPublicar primeiro = Criar();
        DocumentoAPublicar segundo = Criar();
        _documentos.ListarAnexosNaoPublicadosAsync(_processoId, Arg.Any<CancellationToken>()).Returns([primeiro, segundo]);
        Result<AnexosDoEditalResult> resultado = await DefinirAsync([new(segundo.Id, "Segundo"), new(primeiro.Id, "Primeiro")]);
        resultado.Value!.Items.Select(item => item.DocumentoId).Should().Equal(segundo.Id, primeiro.Id);
        primeiro.ApresentacaoNoEdital!.Nome.Should().Be("Primeiro.pdf");
        await _unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_QuantidadeExcedida_RecusaSemGravar()
    {
        PrepararProcesso();
        DocumentoAPublicar[] documentos = [.. Enumerable.Range(0, 21).Select(_ => Criar())];
        _documentos.ListarAnexosNaoPublicadosAsync(_processoId, Arg.Any<CancellationToken>()).Returns(documentos);
        Result<AnexosDoEditalResult> resultado = await DefinirAsync([.. documentos.Select(d => new AnexoSolicitadoDoEdital(d.Id, "Nome"))]);
        resultado.Errors.Select(erro => erro.Error.Code).Should().Contain("AnexoDoEdital.QuantidadeExcedida");
        await _unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ProcessoPublicado_RecusaSemLerOuGravar()
    {
        ProcessoSeletivo processo = ApoioDaCascataDeRemanejamento.NovoProcessoPublicado();
        _processos.ObterParaMutacaoAsync(_processoId, Arg.Any<CancellationToken>()).Returns(processo);
        Result<AnexosDoEditalResult> resultado = await DefinirAsync([]);
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.MutacaoPosPublicacaoBloqueada");
        await _documentos.DidNotReceive().ListarAnexosNaoPublicadosAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _unidade.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private void PrepararProcesso()
    {
        ProcessoSeletivo processo = ProcessoSeletivo.Criar("Processo", TiposDeProcessoDeTeste.Sisu,
            OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());
        _processos.ObterParaMutacaoAsync(_processoId, Arg.Any<CancellationToken>()).Returns(processo);
    }

    private Task<Result<AnexosDoEditalResult>> ListarAsync() => ListarAnexosDoEditalQueryHandler.Handle(
        new(_processoId), _donos, _documentos, CancellationToken.None);

    private Task<Result<AnexosDoEditalResult>> DefinirAsync(IReadOnlyList<AnexoSolicitadoDoEdital> anexos) =>
        DefinirAnexosDoEditalCommandHandler.Handle(new(_processoId, anexos), _rascunhos, _processos, _documentos, _unidade, CancellationToken.None);

    private DocumentoAPublicar Criar() => DocumentoAPublicar.IniciarPendente(_processoId, FinalidadeDoDocumento.AnexoDoEdital,
        "arquivo", TiposDeMidiaDeArquivo.Pdf, new RelogioFixo(), TimeSpan.FromMinutes(15)).Value!;
    private sealed class RelogioFixo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    }

}
