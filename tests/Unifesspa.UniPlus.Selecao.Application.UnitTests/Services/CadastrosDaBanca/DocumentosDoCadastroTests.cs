namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.ExigenciaDaEtapaDeTeste;

public sealed class DocumentosDoCadastroTests
{
    private readonly CenarioDosDocumentosDoCadastro _cenario = new();

    [Fact(DisplayName = "Na segunda convocação valem os documentos da inscrição e da primeira, cada um com o comprovante do envio que o trouxe")]
    public async Task SegundaConvocacao_MantemODocumentoVigenteDeEnvioAnterior()
    {
        RegraDeComprovacao[] regras = [DaEtapa(), DaEtapa(), DaEtapa(), DaEtapa()];
        CadastroALer primeira = await _cenario.ConvocarAsync(Publicar(regras));
        CadastroALer segunda = await _cenario.ConvocarAsync(primeira.Cadastro.Versao.VersaoConfiguracaoId);
        CenarioDosDocumentosDoCadastro.Envio[] envios = [_cenario.Inscricao, _cenario.EnviarHabilitacao(primeira), _cenario.EnviarHabilitacao(segunda)];
        for (int i = 0; i < envios.Length; i++) _cenario.Entregar(envios[i], regras[i]);

        DocumentosEDadosDoCadastro obtido = await _cenario.ObterAsync(segunda);

        obtido.Documentos.Select(static documento => (documento.Exigencia.Id, documento.Comprovante?.Id, documento.Comprovante?.Instante)).Should().Equal(
            [.. envios.Select((envio, i) => (Id(regras[i]), (Guid?)envio.ComprovanteId, (DateTimeOffset?)envio.Instante)), (Id(regras[3]), null, null)]);
        obtido.EnviadoEm.Should().Be(envios[2].Instante);
        obtido.ComprovantesVigentes.Should().Equal(envios.Select(static envio => envio.ComprovanteId));
    }

    [Fact(DisplayName = "Com o formulário enviado de novo, o comprovante é o mais recente, ainda que nenhum documento tenha vindo na convocação")]
    public async Task Reenvio_ValeOComprovanteMaisRecente()
    {
        CadastroALer cadastro = await _cenario.ConvocarAsync(Publicar(DaEtapa()));
        _cenario.EnviarHabilitacao(cadastro);
        CenarioDosDocumentosDoCadastro.Envio reenvio = _cenario.EnviarHabilitacao(cadastro);

        DocumentosEDadosDoCadastro obtido = await _cenario.ObterAsync(cadastro);

        obtido.ComprovantesVigentes.Should().Equal(reenvio.ComprovanteId);
        obtido.EnviadoEm.Should().Be(reenvio.Instante);
        obtido.Documentos.Should().ContainSingle().Which.ConteudoPrecisaSerJulgado.Should().BeFalse();
    }

    [Fact(DisplayName = "Só o arquivo verificado é mostrado, com o número que a pessoa candidata também vê")]
    public async Task Arquivos_SoOsVerificados()
    {
        RegraDeComprovacao comRecusado = DaEtapa();
        RegraDeComprovacao emVerificacao = DaEtapa();
        CadastroALer cadastro = await _cenario.ConvocarAsync(Publicar(comRecusado, emVerificacao));
        CenarioDosDocumentosDoCadastro.Envio envio = _cenario.EnviarHabilitacao(cadastro);
        ArquivoDaApresentacao[] arquivos = _cenario.Entregar(envio, comRecusado, SituacaoDoArquivoDoCandidato.Recusado, SituacaoDoArquivoDoCandidato.Verificado);
        _cenario.Entregar(envio, emVerificacao, SituacaoDoArquivoDoCandidato.EmVerificacao);

        DocumentosEDadosDoCadastro obtido = await _cenario.ObterAsync(cadastro);

        obtido.Documentos[0].Arquivos.Should().Equal(new ArquivoDoCadastro(arquivos[1].Id, "Arquivo 2", FormatoPermitido.Pdf, 2048, arquivos[1].HashSha256!));
        obtido.Documentos[1].Arquivos.Should().BeEmpty();
        obtido.Documentos[1].Comprovante.Should().BeNull();
    }

    [Fact(DisplayName = "A exigência que usa o arquivo enviado em outra traz o arquivo e o comprovante dela")]
    public async Task ArquivoDeOutraExigencia_VemComOMesmoEnvio()
    {
        RegraDeComprovacao origem = DaEtapa();
        RegraDeComprovacao dependente = RegraDeComprovacao.CriarRegraDeDocumento(
            DocumentoExigidoDeTeste.Novo().NaEtapa(_cenario.Etapa.Id).ComOArquivoDe(origem.DocumentoExigido!).Criar().Value!, 1).Value!;
        CadastroALer cadastro = await _cenario.ConvocarAsync(Publicar(origem, dependente));
        CenarioDosDocumentosDoCadastro.Envio envio = _cenario.EnviarHabilitacao(cadastro);
        Guid arquivo = _cenario.Entregar(envio, origem).Single().Id;

        DocumentosEDadosDoCadastro obtido = await _cenario.ObterAsync(cadastro);

        obtido.Documentos.Should().HaveCount(2).And.OnlyContain(documento => documento.Arquivos.Single().Id == arquivo && documento.Comprovante!.Id == envio.ComprovanteId);
    }

    [Fact(DisplayName = "O documento de outra etapa cumpre o grupo e dispensa o da etapa, mas não aparece")]
    public async Task Grupo_CumpridoPorDocumentoDeOutraEtapa_Dispensa()
    {
        RegraDeComprovacao daEtapa = DaEtapa();
        RegraDeComprovacao daOutra = Exigir(Guid.CreateVersion7(), ClassificacaoDeProtecao.Pessoal, (CenarioDosDadosAnalisados.Escola, "PUBLICA"));
        _cenario.Processo.Responder(CenarioDosDadosAnalisados.Escola, "PUBLICA");
        CadastroALer cadastro = await _cenario.ConvocarAsync(Publicar(
            RegraDeComprovacao.ReidratarGrupo(Guid.CreateVersion7(), 0, new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), [], [daEtapa, daOutra], null)));
        _cenario.Entregar(_cenario.EnviarHabilitacao(cadastro), daOutra);

        DocumentoDoCadastro documento = (await _cenario.ObterAsync(cadastro)).Documentos.Should().ContainSingle().Subject;

        documento.Exigencia.Id.Should().Be(Id(daEtapa));
        documento.Dispensada.Should().BeTrue();
    }

    [Fact(DisplayName = "A exigência que não se aplica não aparece, e a facultativa não entregue aparece como tal")]
    public async Task Documentos_SoOsQueSeAplicam()
    {
        RegraDeComprovacao facultativa = RegraDeComprovacao.CriarRegraDeDocumento(
            DocumentoExigidoDeTeste.Novo().NaEtapa(_cenario.Etapa.Id).Facultativa().Criar().Value!, 0).Value!;
        _cenario.Processo.Responder(CenarioDosDadosAnalisados.Escola, "PRIVADA");
        CadastroALer cadastro = await _cenario.ConvocarAsync(Publicar(facultativa, DaEtapa((CenarioDosDadosAnalisados.Escola, "PUBLICA"))));

        DocumentoDoCadastro documento = (await _cenario.ObterAsync(cadastro)).Documentos.Should().ContainSingle().Subject;

        documento.Exigencia.Obrigatorio.Should().BeFalse();
        (documento.ConteudoPrecisaSerJulgado, documento.SemAcesso, documento.Dispensada).Should().Be((false, false, false));
    }

    [Theory(DisplayName = "Sem a resposta do formulário ainda não enviado, a exigência aparece como indefinida, e nenhum dado se abre por ela")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RespostaDaHabilitacao_SemEnvio_DeixaAExigenciaIndefinida(bool enviada)
    {
        CadastroALer cadastro = await _cenario.ConvocarAsync(Publicar(DaEtapa((CenarioDosDadosAnalisados.RendaDeclarada, "BAIXA"))));
        if (enviada) _cenario.EnviarHabilitacao(cadastro, renda: "BAIXA");

        DocumentosEDadosDoCadastro obtido = await _cenario.ObterAsync(cadastro);

        obtido.Documentos.Should().ContainSingle().Which.Indefinida.Should().Be(!enviada);
        obtido.Dados.DoCandidato.Should().BeEquivalentTo(enviada ? [CenarioDosDadosAnalisados.RendaDeclarada] : Array.Empty<string>());
    }

    [Fact(DisplayName = "O formulário enviado só na primeira convocação vale para o cadastro da segunda: a resposta conta e o documento aparece")]
    public async Task FormularioEnviadoSoNaPrimeira_ValeNaSegunda()
    {
        RegraDeComprovacao dosDeBaixaRenda = DaEtapa((CenarioDosDadosAnalisados.RendaDeclarada, "BAIXA"));
        CadastroALer primeira = await _cenario.ConvocarAsync(Publicar(dosDeBaixaRenda));
        CadastroALer segunda = await _cenario.ConvocarAsync(primeira.Cadastro.Versao.VersaoConfiguracaoId);
        CenarioDosDocumentosDoCadastro.Envio envio = _cenario.EnviarHabilitacao(primeira, renda: "BAIXA");
        Guid arquivo = _cenario.Entregar(envio, dosDeBaixaRenda).Single().Id;

        DocumentosEDadosDoCadastro obtido = await _cenario.ObterAsync(segunda);

        DocumentoDoCadastro documento = obtido.Documentos.Should().ContainSingle().Subject;
        (documento.Indefinida, documento.Arquivos.Single().Id, documento.Comprovante!.Id).Should().Be((false, arquivo, envio.ComprovanteId));
        obtido.Dados.DoCandidato.Should().BeEquivalentTo([CenarioDosDadosAnalisados.RendaDeclarada]);
        obtido.EnviadoEm.Should().BeNull();
        obtido.ComprovantesVigentes.Should().Equal(envio.ComprovanteId);
    }

    [Fact(DisplayName = "A leitura registra todos os envios que usou: o da inscrição e o da primeira convocação, sem documento, e o que trouxe o documento")]
    public async Task ComprovantesDaRevisao_IncluemOsEnviosQueSoTrouxeramRespostas()
    {
        RegraDeComprovacao regra = DaEtapa();
        CadastroALer primeira = await _cenario.ConvocarAsync(Publicar(regra));
        CadastroALer segunda = await _cenario.ConvocarAsync(primeira.Cadastro.Versao.VersaoConfiguracaoId);
        CenarioDosDocumentosDoCadastro.Envio soComRespostas = _cenario.EnviarHabilitacao(primeira, renda: "BAIXA");
        CenarioDosDocumentosDoCadastro.Envio comDocumento = _cenario.EnviarHabilitacao(segunda);
        _cenario.Entregar(comDocumento, regra);

        DocumentosEDadosDoCadastro obtido = await _cenario.ObterAsync(segunda);

        obtido.ComprovantesVigentes.Should().Equal(comDocumento.ComprovanteId);
        obtido.ComprovantesDaRevisao.Should().BeEquivalentTo(
            [_cenario.Inscricao.ComprovanteId, soComRespostas.ComprovanteId, comDocumento.ComprovanteId]);
    }

    [Theory(DisplayName = "O público não cumprido não traz documento nem dado, e o que não se sabe se foi cumprido traz a exigência indefinida, sem abrir arquivo")]
    [InlineData("ALTA", 0)]
    [InlineData(null, 1)]
    public async Task Publico_NaoCumpridoOuIndefinido_NadaSeAbre(string? renda, int documentos)
    {
        CenarioDosDocumentosDoCadastro cenario = new(ExibicaoDeTeste.Quando(CenarioDosDadosAnalisados.RendaDeclarada, Operador.Igual, "BAIXA"));
        RegraDeComprovacao regra = Exigir(cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal);
        CadastroALer cadastro = await cenario.ConvocarAsync(cenario.Processo.Publicar([cenario.Etapa], regra));
        cenario.Entregar(cenario.Inscricao, regra);
        if (renda is not null) cenario.EnviarHabilitacao(cadastro, renda);

        DocumentosEDadosDoCadastro obtido = await cenario.ObterAsync(cadastro);

        obtido.Documentos.Should().HaveCount(documentos).And.OnlyContain(static documento => documento.Indefinida && !documento.AcessoPermitido);
        obtido.Dados.Should().BeSameAs(DadosAnalisados.Nenhum);
    }

    [Fact(DisplayName = "O documento de cada membro da família traz só os arquivos dele")]
    public async Task Membros_CadaUmComOProprioDocumento()
    {
        RegraDeComprovacao porMembro = PorMembro(CenarioDosDadosAnalisados.Familia, _cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal,
            (CandidatoComoMembro.DadoParentesco, "MAE"), (CandidatoComoMembro.DadoParentesco, "IRMAO"));
        _cenario.Processo.ComMembro("m-1", "MAE", "1980-01-01").ComMembro("m-2", "IRMAO", "2010-01-01");
        CadastroALer cadastro = await _cenario.ConvocarAsync(Publicar(porMembro));
        Guid arquivo = _cenario.Entregar(_cenario.EnviarHabilitacao(cadastro), porMembro, "m-2").Single().Id;

        IReadOnlyList<DocumentoDoCadastro> documentos = (await _cenario.ObterAsync(cadastro)).Documentos;

        documentos.Select(static documento => (documento.GrupoCodigo, documento.OcorrenciaId, documento.Arquivos.Count))
            .Should().Equal((CenarioDosDadosAnalisados.Familia, "m-1", 0), (CenarioDosDadosAnalisados.Familia, "m-2", 1));
        documentos[1].Arquivos.Single().Id.Should().Be(arquivo);
    }

    [Fact(DisplayName = "Vários cadastros de uma vez saem cada um pela versão, pela modalidade e pelo envio da própria convocação")]
    public async Task VariosCadastros_CadaUmPelaPropriaConvocacao()
    {
        RegraDeComprovacao daPrimeira = DaEtapa((BancasDaChamadaDeTeste.ModalidadeDaConvocacao, "LB_PPI"));
        RegraDeComprovacao daSegunda = DaEtapa();
        CadastroALer cotista = await _cenario.ConvocarAsync(Publicar(daPrimeira));
        CadastroALer ampla = await _cenario.ConvocarAsync(cotista.Cadastro.Versao.VersaoConfiguracaoId, "AC");
        CadastroALer retificada = await _cenario.ConvocarAsync(Publicar(daSegunda));
        DateTimeOffset enviadoEm = _cenario.EnviarHabilitacao(retificada).Instante;

        IReadOnlyDictionary<Guid, DocumentosEDadosDoCadastro> obtidos = (await _cenario.TentarObterAsync(cotista, ampla, retificada)).Value!;

        obtidos[cotista.AvaliacaoId].Documentos.Single().Exigencia.Id.Should().Be(Id(daPrimeira));
        obtidos[ampla.AvaliacaoId].Documentos.Should().BeEmpty();
        obtidos[retificada.AvaliacaoId].Documentos.Single().Exigencia.Id.Should().Be(Id(daSegunda));
        obtidos.Values.Select(static obtido => obtido.EnviadoEm).Should().BeEquivalentTo(new DateTimeOffset?[] { null, null, enviadoEm });
    }

    private Guid Publicar(params RegraDeComprovacao[] regras) => _cenario.Processo.Publicar([_cenario.Etapa], regras);

    private RegraDeComprovacao DaEtapa(params (string Dado, object Valor)[] alternativas) =>
        Exigir(_cenario.Etapa.Id, ClassificacaoDeProtecao.Pessoal, alternativas);

    private static Guid Id(RegraDeComprovacao regra) => regra.DocumentoExigido!.Id;
}
