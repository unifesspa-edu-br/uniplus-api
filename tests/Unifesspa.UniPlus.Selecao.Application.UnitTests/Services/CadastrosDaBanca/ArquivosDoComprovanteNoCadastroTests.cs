namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.ExigenciaDaEtapaDeTeste;

public sealed class ArquivosDoComprovanteNoCadastroTests
{
    private readonly CenarioDosDocumentosDoCadastro _cenario = new();

    [Fact(DisplayName = "O arquivo que nenhum comprovante lista não aparece, e a exigência fica como não entregue")]
    public async Task ArquivoForaDosComprovantes_NaoAparece()
    {
        RegraDeComprovacao regra = DaEtapa();
        CadastroALer cadastro = await ConvocarAsync(regra);
        _cenario.Entregar(_cenario.Inscricao, regra);
        _cenario.Listar(_cenario.Inscricao);

        DocumentoDoCadastro documento = (await _cenario.ObterAsync(cadastro)).Documentos.Should().ContainSingle().Subject;

        documento.Arquivos.Should().BeEmpty();
        documento.Comprovante.Should().BeNull();
    }

    [Fact(DisplayName = "De dois arquivos do documento, aparece o que consta do comprovante, com o número que a pessoa candidata vê")]
    public async Task SoUmDosArquivosListado_MantemONumero()
    {
        RegraDeComprovacao regra = DaEtapa();
        CadastroALer cadastro = await ConvocarAsync(regra);
        ArquivoDaApresentacao[] arquivos = _cenario.Entregar(
            _cenario.Inscricao, regra, SituacaoDoArquivoDoCandidato.Verificado, SituacaoDoArquivoDoCandidato.Verificado);
        _cenario.Listar(_cenario.Inscricao, arquivos[1]);

        DocumentoDoCadastro documento = (await _cenario.ObterAsync(cadastro)).Documentos.Should().ContainSingle().Subject;

        documento.Arquivos.Select(static arquivo => (arquivo.Id, arquivo.Rotulo)).Should().Equal((arquivos[1].Id, "Arquivo 2"));
    }

    [Fact(DisplayName = "O comprovante anterior do mesmo envio não entra na soma")]
    public async Task ComprovanteAnteriorDoMesmoEnvio_NaoConta()
    {
        RegraDeComprovacao regra = DaEtapa();
        CadastroALer cadastro = await ConvocarAsync(regra);
        CenarioDosDocumentosDoCadastro.Envio primeiro = _cenario.EnviarHabilitacao(cadastro);
        ArquivoDaApresentacao[] arquivos = _cenario.Entregar(
            primeiro, regra, SituacaoDoArquivoDoCandidato.Verificado, SituacaoDoArquivoDoCandidato.Verificado);
        _cenario.Listar(primeiro, arquivos[0]);
        _cenario.Listar(_cenario.EnviarHabilitacao(cadastro), arquivos[1]);
        _cenario.Listar(_cenario.Inscricao);

        DocumentoDoCadastro documento = (await _cenario.ObterAsync(cadastro)).Documentos.Should().ContainSingle().Subject;

        documento.Arquivos.Select(static arquivo => arquivo.Id).Should().Equal(arquivos[1].Id);
    }

    [Fact(DisplayName = "O comprovante da inscrição e o da convocação somam os arquivos de cada um")]
    public async Task InscricaoEConvocacao_SomamOsArquivos()
    {
        (RegraDeComprovacao daInscricao, RegraDeComprovacao daConvocacao) = (DaEtapa(), DaEtapa());
        CadastroALer cadastro = await ConvocarAsync(daInscricao, daConvocacao);
        CenarioDosDocumentosDoCadastro.Envio envio = _cenario.EnviarHabilitacao(cadastro);
        ArquivoDaApresentacao primeiro = EntregarListandoOPrimeiro(_cenario.Inscricao, daInscricao);
        ArquivoDaApresentacao segundo = EntregarListandoOPrimeiro(envio, daConvocacao);

        IReadOnlyList<DocumentoDoCadastro> documentos = (await _cenario.ObterAsync(cadastro)).Documentos;

        documentos.SelectMany(static documento => documento.Arquivos).Select(static arquivo => arquivo.Id).Should().Equal(primeiro.Id, segundo.Id);
    }

    [Fact(DisplayName = "Trocado o arquivo numa correção, aparece o que o comprovante da correção lista")]
    public async Task Correcao_ArquivoTrocado_ApareceONovo()
    {
        RegraDeComprovacao regra = DaEtapa();
        CadastroALer cadastro = await ConvocarAsync(regra);
        ArquivoDaApresentacao[] arquivos = _cenario.Entregar(
            _cenario.Inscricao, regra, SituacaoDoArquivoDoCandidato.Verificado, SituacaoDoArquivoDoCandidato.Verificado);
        _cenario.Listar(_cenario.Inscricao, arquivos[0]);
        _cenario.Listar(_cenario.CorrigirInscricao(), arquivos[1]);

        DocumentoDoCadastro documento = (await _cenario.ObterAsync(cadastro)).Documentos.Should().ContainSingle().Subject;

        documento.Arquivos.Select(static arquivo => arquivo.Id).Should().Equal(arquivos[1].Id);
    }

    [Theory(DisplayName = "O documento comprovado num envio continua valendo quando um envio posterior, de outro formulário, não o lista")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EnvioPosteriorDeOutroFormulario_NaoEscondeODocumento(bool daInscricao)
    {
        RegraDeComprovacao regra = DaEtapa();
        CadastroALer cadastro = await ConvocarAsync(regra);
        CenarioDosDocumentosDoCadastro.Envio comODocumento = daInscricao ? _cenario.Inscricao : _cenario.EnviarHabilitacao(cadastro);
        ArquivoDaApresentacao arquivo = EntregarListandoOPrimeiro(comODocumento, regra);
        CenarioDosDocumentosDoCadastro.Envio outro = daInscricao ? _cenario.EnviarHabilitacao(cadastro) : _cenario.CorrigirInscricao();
        _cenario.Listar(outro);

        DocumentoDoCadastro documento = (await _cenario.ObterAsync(cadastro)).Documentos.Should().ContainSingle().Subject;

        documento.Arquivos.Select(static lido => lido.Id).Should().Equal(arquivo.Id);
    }

    [Theory(DisplayName = "Com duas convocações, vale o documento que consta do comprovante de qualquer uma delas")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DuasConvocacoes_ODocumentoDeQualquerComprovanteVale(bool listadoNaPrimeira)
    {
        RegraDeComprovacao regra = DaEtapa();
        CadastroALer primeira = await ConvocarAsync(regra);
        CadastroALer segunda = await _cenario.ConvocarAsync(primeira.Cadastro.Versao.VersaoConfiguracaoId);
        CenarioDosDocumentosDoCadastro.Envio naPrimeira = _cenario.EnviarHabilitacao(primeira);
        CenarioDosDocumentosDoCadastro.Envio naSegunda = _cenario.EnviarHabilitacao(segunda);
        ArquivoDaApresentacao arquivo = _cenario.Entregar(naPrimeira, regra, SituacaoDoArquivoDoCandidato.Verificado, SituacaoDoArquivoDoCandidato.Verificado)[0];
        _cenario.Listar(naPrimeira, listadoNaPrimeira ? [arquivo] : []);
        _cenario.Listar(naSegunda, listadoNaPrimeira ? [] : [arquivo]);
        _cenario.Listar(_cenario.Inscricao);

        DocumentoDoCadastro documento = (await _cenario.ObterAsync(segunda)).Documentos.Should().ContainSingle().Subject;

        documento.Arquivos.Select(static lido => lido.Id).Should().Equal(arquivo.Id);
    }

    [Fact(DisplayName = "O documento de outra etapa que não consta do comprovante não cumpre o grupo")]
    public async Task Grupo_ArquivoForaDosComprovantes_NaoDispensa()
    {
        RegraDeComprovacao daEtapa = DaEtapa();
        RegraDeComprovacao daOutra = Exigir(Guid.CreateVersion7(), ClassificacaoDeProtecao.Pessoal, (CenarioDosDadosAnalisados.Escola, "PUBLICA"));
        _cenario.Processo.Responder(CenarioDosDadosAnalisados.Escola, "PUBLICA");
        CadastroALer cadastro = await ConvocarAsync(
            RegraDeComprovacao.ReidratarGrupo(Guid.CreateVersion7(), 0, new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), [], [daEtapa, daOutra], null));
        CenarioDosDocumentosDoCadastro.Envio envio = _cenario.EnviarHabilitacao(cadastro);
        _cenario.Entregar(envio, daOutra);
        _cenario.Listar(envio);
        _cenario.Listar(_cenario.Inscricao);

        DocumentoDoCadastro documento = (await _cenario.ObterAsync(cadastro)).Documentos.Should().ContainSingle().Subject;

        documento.Dispensada.Should().BeFalse();
    }

    [Theory(DisplayName = "O arquivo que outra exigência aproveita aparece nas duas quando o comprovante o lista, e em nenhuma quando não lista")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ArquivoAproveitado_SegueOComprovante(bool listado)
    {
        RegraDeComprovacao origem = DaEtapa();
        RegraDeComprovacao queUsa = RegraDeComprovacao.CriarRegraDeDocumento(
            DocumentoExigidoDeTeste.Novo().NaEtapa(_cenario.Etapa.Id).ComOArquivoDe(origem.DocumentoExigido!).Criar().Value!, 1).Value!;
        CadastroALer cadastro = await ConvocarAsync(origem, queUsa);
        ArquivoDaApresentacao arquivo = _cenario.Entregar(_cenario.Inscricao, origem).Single();
        _cenario.Listar(_cenario.Inscricao, listado ? [arquivo] : []);

        IReadOnlyList<DocumentoDoCadastro> documentos = (await _cenario.ObterAsync(cadastro)).Documentos;

        documentos.SelectMany(static documento => documento.Arquivos).Select(static lido => lido.Id)
            .Should().Equal(listado ? [arquivo.Id, arquivo.Id] : []);
    }

    [Fact(DisplayName = "Arquivos iguais de duas inscrições não se confundem")]
    public void ComprovadosDe_SoOsDaPropriaInscricao()
    {
        (Guid propria, Guid alheia, Guid envio) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        DocumentosEntreguesDeTeste entregues = new(propria);
        ArquivoDaApresentacao arquivo = entregues.Entregar(envio, DaEtapa().DocumentoExigido!, membro: null).Single();
        ApresentacaoDeDocumento documento = entregues.Dos([envio], []).Apresentacoes.Single();
        DocumentosDosEnvios lidos = new([], [], [new(alheia, [DocumentosEntreguesDeTeste.DoComprovante(documento, arquivo.HashSha256!)])]);

        lidos.ComprovadosDe(alheia).Contem(documento, arquivo).Should().BeTrue();
        lidos.ComprovadosDe(propria).Contem(documento, arquivo).Should().BeFalse();
    }

    // Dois arquivos verificados no documento, e só o primeiro no comprovante do envio.
    private ArquivoDaApresentacao EntregarListandoOPrimeiro(CenarioDosDocumentosDoCadastro.Envio envio, RegraDeComprovacao regra)
    {
        ArquivoDaApresentacao listado = _cenario.Entregar(envio, regra, SituacaoDoArquivoDoCandidato.Verificado, SituacaoDoArquivoDoCandidato.Verificado)[0];
        _cenario.Listar(envio, listado);
        return listado;
    }

    private async Task<CadastroALer> ConvocarAsync(params RegraDeComprovacao[] regras) =>
        await _cenario.ConvocarAsync(_cenario.Processo.Publicar([_cenario.Etapa], regras));

    private RegraDeComprovacao DaEtapa() => Exigir(_cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal);
}
