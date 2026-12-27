namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ReexamesDoConteudoDaBancaTests
{
    [Fact]
    public async Task DoArquivoAsync_Concluido_MostraConclusao()
    {
        CenarioDoReexameDoConteudo cenario = await CenarioDoReexameDoConteudo.CriarAsync();
        cenario.Concluir(cenario.Origem());
        DocumentoDoRecursoParaABancaDto documento = (await cenario.ConsultarAsync()).Value!.Recursos.Single().Documentos.Single();
        documento.Reexames!.Single().Situacao.Codigo.Should().Be("CONCLUIDO");
        documento.Reexames!.Single().Conclusao!.Texto.Should().Be("Conclusão fictícia.");
    }

    [Fact]
    public async Task DoArquivoAsync_ArquivoRecusado_MostraNaoReexaminado()
    {
        CenarioDoReexameDoConteudo cenario = await CenarioDoReexameDoConteudo.CriarAsync(recusado: true);
        cenario.Origem();
        DocumentoDoRecursoParaABancaDto documento = (await cenario.ConsultarAsync()).Value!.Recursos.Single().Documentos.Single();
        documento.Reexames!.Single().Situacao.Codigo.Should().Be("NAO_REEXAMINADO");
        documento.Reexames!.Single().Conclusao.Should().BeNull();
    }

    [Fact]
    public async Task DoArquivoAsync_SemReenvio_OmiteReexames()
    {
        CenarioDoReexameDoConteudo cenario = await CenarioDoReexameDoConteudo.CriarAsync();
        DocumentoDoRecursoParaABancaDto documento = (await cenario.ConsultarAsync()).Value!.Recursos.Single().Documentos.Single();
        documento.Reexames.Should().BeNull();
        System.Text.Json.JsonSerializer.Serialize(documento, System.Text.Json.JsonSerializerOptions.Web).Should().NotContain("reexames");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LerAsync_ReexamePendenteOuEmVerificacao_Recusa(bool emVerificacao)
    {
        CenarioDoReexameDoConteudo cenario = await CenarioDoReexameDoConteudo.CriarAsync(emVerificacao: emVerificacao);
        cenario.Origem();
        Result<ConteudoDoRecursoParaABancaDto> resultado = await cenario.ConsultarAsync();
        resultado.Error!.Code.Should().Be(JulgamentoDeRecursoErrors.JulgamentoNaoEncontrado().Code);
        resultado.Value.Should().BeNull();
    }

    [Fact]
    public async Task DoArquivoAsync_SemPermissao_MostraSituacaoSemDecifrar()
    {
        CenarioDoReexameDoConteudo cenario = await CenarioDoReexameDoConteudo.CriarAsync();
        cenario.Concluir(cenario.Origem());
        Result<IReadOnlyList<ReexameDoDocumentoParaABancaDto>?> resultado = await cenario.DoArquivoAsync(permite: false);
        resultado.Value!.Single().Situacao.Codigo.Should().Be("CONCLUIDO");
        resultado.Value!.Single().Conclusao.Should().BeNull();
        await cenario.Cifrador.DidNotReceiveWithAnyArgs().DecifrarItemAsync(default, default!, default);
    }

    [Fact]
    public async Task DoArquivoAsync_DuasBancasNoMesmoArquivo_MostraAmbasEmOrdem()
    {
        CenarioDoReexameDoConteudo cenario = await CenarioDoReexameDoConteudo.CriarAsync();
        Guid menor = Guid.Parse("00000000-0000-0000-0000-000000000001");
        Guid maior = Guid.Parse("00000000-0000-0000-0000-000000000002");
        cenario.Concluir(cenario.Origem(maior), "Segunda conclusão.");
        cenario.Concluir(cenario.Origem(menor), "Primeira conclusão.");
        DocumentoDoRecursoParaABancaDto documento = (await cenario.ConsultarAsync()).Value!.Recursos.Single().Documentos.Single();
        documento.Reexames!.Select(item => item.Conclusao!.Texto).Should().Equal("Primeira conclusão.", "Segunda conclusão.");
    }
}

internal sealed class CenarioDoReexameDoConteudo
{
    private readonly CenarioDosDocumentosDoRecurso _cenario = new();
    private readonly List<ArquivoReenviado> _arquivos = [];
    private readonly List<ReexameDeDocumento> _conclusoes = [];
    private readonly IReexamesDosRecursos _reexames = Substitute.For<IReexamesDosRecursos>();
    private ArquivoDaApresentacao _arquivo = null!;
    private RecursoApresentado _recurso = null!;
    private ReexamesDoConteudoDaBanca _servico = null!;
    private JulgamentoDeRecurso _julgamento = null!;

    internal ICifradorDoParecer Cifrador { get; } = Substitute.For<ICifradorDoParecer>();

    internal static async Task<CenarioDoReexameDoConteudo> CriarAsync(bool recusado = false, bool emVerificacao = false)
    {
        CenarioDoReexameDoConteudo cenario = new();
        await cenario.PrepararAsync(recusado, emVerificacao);
        return cenario;
    }

    private async Task PrepararAsync(bool recusado, bool emVerificacao)
    {
        _arquivo = recusado || emVerificacao ? await _cenario.EmVerificacao() : await _cenario.Verificado();
        (await _cenario.Recurso.Apresentar(CenarioDoRecurso.Pedido())).IsSuccess.Should().BeTrue();
        if (recusado) { _arquivo.RegistrarRecusa(MotivoDeRecusaDoArquivo.NaoPassouNaVerificacaoDeSeguranca).Should().BeTrue(); }
        _recurso = (await _cenario.Recurso.Recursos.ListarDaInscricaoAsync(_cenario.Recurso.Inscricao.Id)).Single();
        _julgamento = JulgamentoDeRecurso.Abrir(CenarioDoRecurso.ProcessoId, _cenario.Recurso.Inscricao.Id,
            _recurso.Decisoes[0].Decisao, _cenario.Recurso.Relogio.GetUtcNow());
        _julgamento.Receber(_recurso.Decisoes[0]);
        ILeituraNoMesmoInstante instante = Substitute.For<ILeituraNoMesmoInstante>();
        instante.LerAsync(Arg.Any<Func<CancellationToken, Task<Result<ConteudoReunido>>>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => chamada.Arg<Func<CancellationToken, Task<Result<ConteudoReunido>>>>()(chamada.Arg<CancellationToken>()));
        _reexames.ListarDasVersoesAsync(default!, default).ReturnsForAnyArgs(_ => Dados());
        _servico = new(new(_cenario.Recurso.Recursos, _cenario.Recurso.Resultados, _cenario.Recurso.Documentos),
            instante, _reexames, null!, null!, Cifrador);
    }

    internal DocumentoReenviadoNoRecurso Origem(Guid? banca = null)
    {
        DocumentoNoRecurso documento = _recurso.VersaoAtual.Conteudo.Documentos.Single();
        DocumentoReenviadoNoRecurso origem = DocumentoReenviadoNoRecurso.De(
            _recurso.VersaoAtual.Id, documento, Guid.CreateVersion7(), banca ?? CenarioDaBancaQueJulga.BancaId);
        _arquivos.Add(new(origem, _arquivo));
        return origem;
    }

    internal void Concluir(DocumentoReenviadoNoRecurso origem, string texto = "Conclusão fictícia.")
    {
        Guid id = Guid.CreateVersion7();
        ReexameDeDocumento conclusao = ReexameDeDocumento.Concluir(origem, Guid.CreateVersion7(),
            new PessoaDaBanca("emissor", "conta", "Pessoa de teste"), id, ConteudoCifradoDoParecer.Reidratar([1]), DateTimeOffset.UnixEpoch);
        _conclusoes.Add(conclusao);
        Cifrador.DecifrarItemAsync(id, conclusao.Conteudo, Arg.Any<CancellationToken>()).Returns(new ConteudoDoItemDoParecer(
            id, ResultadoDoItemDoParecer.Aceito, null, [], texto, new ArquivosAnalisados(0, null))
        { DataDeEmissao = null, DataDeVencimento = null });
    }

    internal Task<Result<ConteudoDoRecursoParaABancaDto>> ConsultarAsync()
    {
        CenarioDoResultadoContestado contestado = new();
        contestado.PublicarSemEnvio();
        MontagemDoConteudoDoRecursoDaBanca montagem = new(_servico, _cenario.Recurso.DocumentosAReenviar,
            new(_cenario.Recurso.ComprovantesDaInscricao, _cenario.Recurso.DocumentosAReenviar, _cenario.Recurso.Integrantes()),
            contestado.Montagem, CenarioDaClassificacaoContestada.SemCalculoPublicado(_cenario.Recurso.Processos));
        RecursoAbertoPelaBanca aberto = new(_julgamento, DecisaoDeAcessoDeTeste.Permitida(PermissaoSelecao.RecursosJulgar.Requisito));
        return montagem.MontarAsync(aberto, CancellationToken.None);
    }

    internal Task<Result<IReadOnlyList<ReexameDoDocumentoParaABancaDto>?>> DoArquivoAsync(bool permite)
    {
        ReexamesDasVersoes dados = Dados();
        ConteudoReunido lido = new([], dados, DocumentoDoReexame.Agrupar(dados.Arquivos, dados.Conclusoes));
        return _servico.DoArquivoAsync(lido, _arquivo.Id, permite, CancellationToken.None);
    }

    private ReexamesDasVersoes Dados() => new(_arquivos, _conclusoes);
}
