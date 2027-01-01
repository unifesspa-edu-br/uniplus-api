namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ResultadoDaChamada;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada.CenarioDoResultadoDaChamada;

public sealed class ConsultaDaListaDaChamadaTests
{
    private static readonly CopiaDaOfertaDeCurso Curso = CopiaDaOfertaDeCurso.Criar(
        "CURSO", "Física", "Licenciatura", "Faculdade", "Marabá", "REGULAR", ["NOTURNO"]).Value!;
    private readonly CenarioDaPublicacaoDoResultadoDaChamada _cenario = new();
    private ChamadaPublicadaView _chamada = null!;
    private DocumentoDoResultado _documento = null!;

    [Fact]
    public async Task Obter_DocumentoDeOutraChamada_Recusa()
    {
        Preparar();
        ChamadaPublicadaView outra = _cenario.Chamadas.Chamar(_cenario.PublicarVersao(), numero: 2);

        Result<DocumentoDoResultadoDto> resultado = await ObterAsync(Lista(outra.ChamadaId, _documento.Id));

        resultado.Error!.Code.Should().Be(ResultadoDaChamadaErrorCodes.NaoEncontrado);
    }

    [Fact]
    public async Task Obter_FaseDaRotaDiferente_Recusa_SemLerODocumento()
    {
        Preparar();

        Result<DocumentoDoResultadoDto> resultado = await ObterAsync(
            new(_cenario.ProcessoId, Guid.CreateVersion7(), _chamada.ChamadaId, _cenario.ProdutoId, _documento.Id));

        resultado.Error!.Code.Should().Be(ResultadoDaChamadaErrorCodes.NaoEncontrado);
        await _cenario.Chamadas.Documentos.DidNotReceiveWithAnyArgs().ObterDaChamadaAsync(default, default, default!, default, default);
    }

    [Fact]
    public async Task Obter_SemPermissaoDePublicar_Recusa_SemLerODocumento()
    {
        Preparar();
        _cenario.PermitirNaUnidade(UnidadesDeTeste.Ceps);

        Result<DocumentoDoResultadoDto> resultado = await ObterAsync(Lista(_chamada.ChamadaId, _documento.Id));

        resultado.Error!.Code.Should().Be(ResultadoDaChamadaErrorCodes.NaoEncontrado);
        await _cenario.Chamadas.Documentos.DidNotReceiveWithAnyArgs().ObterDaChamadaAsync(default, default, default!, default, default);
    }

    [Fact]
    public async Task Obter_ListaPronta_DevolveDocumentoComColunasDaLista()
    {
        Preparar();

        DocumentoDoResultadoDto documento = await ListaProntaAsync();

        documento.Id.Should().Be(_documento.Id);
        documento.Situacao.Codigo.Should().Be(SituacaoDoDocumentoDoResultado.Pronto.Codigo());
        documento.ContaPodeAbrirArquivos.Should().BeTrue();
        documento.Arquivos.Should().HaveCount(2);
        documento.Arquivos[0].Colunas!.Select(static coluna => coluna.Cabecalho)
            .Should().Equal("Número de inscrição", "Análise documental", "Motivo");
        documento.Arquivos[1].Colunas!.Select(static coluna => coluna.Cabecalho)
            .Should().Equal("Curso", "Número de inscrição", "Análise documental", "Motivo");
    }

    [Fact]
    public async Task Obter_BancasForaDaOrdemDoEnum_UsaOsCabecalhosDoArquivo()
    {
        (FaseCronograma fase, ChamadaPublicadaView chamada, DocumentoDoResultado documento) = PrepararDuasBancas();

        Result<DocumentoDoResultadoDto> resultado = await ObterAsync(
            new(_cenario.ProcessoId, fase.Id, chamada.ChamadaId, fase.Produtos.Single().Id, documento.Id));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Arquivos[0].Colunas!.Select(static coluna => coluna.Cabecalho).Should()
            .Equal(CabecalhosDoArquivo(LinhaComDuasBancas()));
    }

    [Fact]
    public async Task Obter_SemPermissaoDeDados_MostraQueNaoPodeAbrirArquivos()
    {
        Preparar();
        _cenario.Chamadas.PermitirNasUnidades(UnidadesDeTeste.Ceps);

        DocumentoDoResultadoDto documento = await ListaProntaAsync();

        documento.ContaPodeAbrirArquivos.Should().BeFalse();
    }

    [Fact]
    public async Task Obter_ConvocadoSemEnvio_DepoisDoPrazo_ConsultaSemEnvioEPreservaAsColunas()
    {
        Preparar();
        _cenario.Chamadas.Convocar(_chamada, modalidade: CenarioDaPublicacaoDoResultadoDaChamada.Modalidade);

        DocumentoDoResultadoDto documento = await ListaProntaAsync();

        documento.Arquivos[0].Colunas!.Select(static coluna => coluna.Cabecalho)
            .Should().Equal("Número de inscrição", "Análise documental", "Motivo");
    }

    [Fact]
    public async Task Tipos_SemEnvio_AcrescentaAnaliseDocumentalQuandoAFaseNaoATem()
    {
        CenarioDoResultadoDaChamada cenario = new();
        FaseCronograma fase = FaseDeHabilitacao();
        VersaoConfiguracao versao = cenario.Publicar(new(fase) { Formularios = [FormularioComFim(fase, FimDoEnvio)] });
        ChamadaPublicadaView chamada = cenario.Chamar(versao);
        Guid produtoId = fase.Produtos.Single().Id;
        ChamadaLocalizada localizada = (await cenario.Localizacao().LocalizarAsync(
            cenario.ProcessoId, fase.Id, chamada.ChamadaId, produtoId, cenario.Agora, CancellationToken.None)).Value!;

        LinhasDaListaDaChamada.Tipos(localizada, semEnvio: false).Should().BeEmpty();
        LinhasDaListaDaChamada.Tipos(localizada, semEnvio: true).Should().Equal(TipoDeBanca.AnaliseDocumental);
    }

    private static string[] CabecalhosDoArquivo(LinhaDaListaDaChamada linha) =>
        [.. TabelaDaListaDaChamada.Cabecalhos(FormatoDeDocumento.Pdf, new SemNome(), TabelaDaListaDaChamada.Tipos([linha]))
            .Select(static coluna => coluna.Cabecalho)];

    private static LinhaDaListaDaChamada LinhaComDuasBancas() => new("123", Guid.NewGuid(), Guid.NewGuid(), Curso,
        [new(TipoDeBanca.Entrevista, SituacaoDaAnaliseNaLista.SemAvaliacao, []),
         new(TipoDeBanca.CorrecaoDeRedacoes, SituacaoDaAnaliseNaLista.SemAvaliacao, [])]);

    private (FaseCronograma Fase, ChamadaPublicadaView Chamada, DocumentoDoResultado Documento) PrepararDuasBancas()
    {
        FaseCronograma fase = FaseComBancas(BancasDeTeste.DaFase(TipoDeBanca.Entrevista),
            BancasDeTeste.DaFase(TipoDeBanca.CorrecaoDeRedacoes));
        VersaoConfiguracao versao = _cenario.Chamadas.Publicar(new ConfiguracaoDaVersaoDeTeste(fase)
        {
            Formularios = [FormularioComFim(fase, FimDoEnvio)],
        });
        _cenario.FasesVigentes(fase);
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(versao);
        string chave = IdentidadeDoItemDoEdital.DaFase(fase, fase.Produtos.Single()).Chave;
        return (fase, chamada, CriarDocumento(chamada, versao, chave));
    }

    private void Preparar()
    {
        VersaoConfiguracao versao = _cenario.PublicarVersao();
        _chamada = _cenario.Chamadas.Chamar(versao);
        _documento = CriarDocumento(_chamada, versao, Chave());
    }

    private DocumentoDoResultado CriarDocumento(ChamadaPublicadaView chamada, VersaoConfiguracao versao, string chave)
    {
        DocumentoDoResultado documento = DocumentoDoResultado.Pedir(OcorrenciaDoItemDoEdital.Criar(_cenario.ProcessoId, chave, 1),
            new ChamadaDeOrigem(chamada.ChamadaId), versao.Id, new string('a', 64),
            new("conta-ficticia", "Pessoa fictícia", _cenario.Chamadas.Agora), _cenario.Chamadas.Agora.AddHours(1),
            AssinantesDaEmissao.Criar([new AssinanteApto(1, "conta-ficticia", "Pessoa fictícia")]));
        _cenario.Chamadas.Documentos.ObterDaChamadaAsync(_cenario.ProcessoId, chamada.ChamadaId, chave, documento.Id, Arg.Any<CancellationToken>())
            .Returns(documento);
        CriarArquivos(documento);
        return documento;
    }

    private void CriarArquivos(DocumentoDoResultado documento)
    {
        Guid inscricao = Guid.NewGuid();
        DocumentoAPublicar pdf = Gravado("lista.pdf", FormatoDeDocumento.Pdf);
        DocumentoAPublicar ods = Gravado("lista.ods", FormatoDeDocumento.Ods);
        documento.Concluir([new(AnexoDoResultado.ResultadoDaHabilitacao, 1, 1, pdf, [inscricao]),
            new(AnexoDoResultado.ResultadoDaHabilitacao, 1, 1, ods, [inscricao])], _cenario.Chamadas.Agora);
        _cenario.Chamadas.Gravados.ListarDoProcessoAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(pedido => new[] { pdf, ods }.Where(arquivo => pedido.ArgAt<IReadOnlyCollection<Guid>>(1).Contains(arquivo.Id)).ToArray());
        _cenario.Chamadas.Gravados.ListarAssinadosDosArquivosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<DocumentoAPublicar>>([]));
        _cenario.Chamadas.Atos.ListarDocumentosJaUsadosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>()));
    }

    private DocumentoAPublicar Gravado(string nome, FormatoDeDocumento formato)
    {
        DocumentoAPublicar arquivo = DocumentoAPublicar.IniciarGerado(_cenario.ProcessoId, nome, formato, _cenario.Chamadas.Agora.AddHours(1));
        arquivo.RegistrarGerado(100, new string('d', 64), _cenario.Chamadas.Agora);
        return arquivo;
    }

    private async Task<DocumentoDoResultadoDto> ListaProntaAsync()
    {
        Result<DocumentoDoResultadoDto> resultado = await ObterAsync(Lista(_chamada.ChamadaId, _documento.Id));
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!;
    }

    private Task<Result<DocumentoDoResultadoDto>> ObterAsync(ObterListaDaChamadaQuery query) =>
        ObterListaDaChamadaQueryHandler.Handle(query, Consulta(), CancellationToken.None);

    private ObterListaDaChamadaQuery Lista(Guid chamadaId, Guid documentoId) =>
        new(_cenario.ProcessoId, _cenario.Habilitacao.Id, chamadaId, _cenario.ProdutoId, documentoId);

    private ConsultaDaListaDaChamada Consulta() => new(Publicacao(), _cenario.Chamadas.Localizacao(), _cenario.Chamadas.Documentos,
        _cenario.Chamadas.ConsultaDocumento(), new AcessoAosArquivosDoResultado(_cenario.Chamadas.Verificador),
        new EnvioDosConvocados(_cenario.Chamadas.Envios), new RelogioFixo(_cenario.Chamadas.Agora));

    private AcessoAPublicacaoDaChamada Publicacao() =>
        new(new ItemDaChamada(_cenario.Chamadas.Chamadas, _cenario.Chamadas.Processos, _cenario.Chamadas.Codecs,
            new RelogioFixo(_cenario.Chamadas.Agora)), _cenario.Fases, _cenario.Chamadas.Verificador);

    private string Chave() => IdentidadeDoItemDoEdital.DaFase(_cenario.Habilitacao, _cenario.Habilitacao.Produtos.Single()).Chave;
}
