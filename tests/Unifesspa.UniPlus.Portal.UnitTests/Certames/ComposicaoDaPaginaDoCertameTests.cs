namespace Unifesspa.UniPlus.Portal.UnitTests.Certames;

using AwesomeAssertions;
using AwesomeAssertions.Specialized;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Portal.Application.Certames;
using Unifesspa.UniPlus.Portal.Application.Certames.Origens;

public sealed class ComposicaoDaPaginaDoCertameTests
{
    private const string Identificador = "medicina-2027";

    private static readonly Guid ProcessoId = Guid.Parse("0192a000-0000-7000-8000-000000000001");
    private static readonly Guid Criador = Guid.Parse("0192a000-0000-7000-8000-0000000000a1");
    private static readonly Guid AberturaId = Guid.Parse("0192a000-0000-7000-8000-0000000000a2");
    private static readonly Guid PrimeiraRetificacaoId = Guid.Parse("0192a000-0000-7000-8000-0000000000a3");
    private static readonly Guid AvisoId = Guid.Parse("0192a000-0000-7000-8000-0000000000a4");
    private static readonly Uri EditalNoAcervo = new("https://acervo.example/editais/2026/ceps/edital-abertura/medicina-2027/0192a000-0000-7000-8000-0000000000a1/abc.pdf");

    /// <summary>
    /// Inverter a ordem da origem mantém o desempate dela: o aviso, registrado depois do edital
    /// na mesma data, vem antes dele.
    /// </summary>
    [Fact]
    public async Task Compoe_os_dados_do_certame_com_a_linha_do_tempo_do_mais_recente_para_o_mais_antigo()
    {
        AtoDaOrigem edital = Ato(Criador, "EDITAL", "Edital de abertura", "012/2026", new(2026, 3, 10), congela: true);
        AtoDaOrigem aviso = Ato(AvisoId, "AVISO", "Aviso", null, new(2026, 3, 10));
        AtoDaOrigem homologacao = Ato(PrimeiraRetificacaoId, "HOMOLOGACAO", "Homologação", "3", new(2026, 4, 2));
        ComposicaoDaPaginaDoCertame composicao = Montar(Encontrado(), new LeituraDosAtos([edital, aviso, homologacao], null));
        Result<PaginaDoCertame> resultado = await composicao.ComporPorIdentificadorAsync(Identificador, CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        PaginaDoCertame pagina = resultado.Value!;
        ConferirDadosDoCertameDeSelecao(pagina);
        pagina.Degradacao.Should().BeNull();
        pagina.LinhaDoTempo.Select(evento => evento.Id).Should().Equal(homologacao.Id, aviso.Id, edital.Id);
    }

    [Fact]
    public async Task Nao_encontrado_da_origem_e_repassado_sem_consultar_publicacoes()
    {
        RegistroFalso registro = new(new LeituraDosAtos([], null));
        ComposicaoDaPaginaDoCertame composicao = new(new ContratoFalso(new ConsultaDoCertame.NaoEncontrado()), registro);

        Result<PaginaDoCertame> resultado = await composicao.ComporPorIdentificadorAsync(Identificador, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(PaginaDoCertameErrorCodes.CertameNaoEncontrado);
        registro.Chamadas.Should().Be(0);
    }

    [Fact]
    public async Task Selecao_indisponivel_nao_serve_pagina_nem_consulta_publicacoes()
    {
        RegistroFalso registro = new(new LeituraDosAtos([], null));
        ComposicaoDaPaginaDoCertame composicao = new(new ContratoFalso(new ConsultaDoCertame.Indisponivel()), registro);

        Result<PaginaDoCertame> resultado = await composicao.ComporPorIdentificadorAsync(Identificador, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(PaginaDoCertameErrorCodes.OrigemIndisponivel);
        registro.Chamadas.Should().Be(0);
    }

    [Theory]
    [InlineData(FalhaNaLeituraDosAtos.OrigemIndisponivel, MotivoDaDegradacao.OrigemIndisponivel)]
    [InlineData(FalhaNaLeituraDosAtos.FalhaNaPaginacao, MotivoDaDegradacao.FalhaNaPaginacao)]
    [InlineData(FalhaNaLeituraDosAtos.LimiteDePaginas, MotivoDaDegradacao.LimiteDePaginas)]
    public async Task Leitura_de_atos_interrompida_degrada_mantendo_o_que_foi_lido(
        FalhaNaLeituraDosAtos falha,
        MotivoDaDegradacao esperado)
    {
        AtoDaOrigem edital = Ato(Criador, "EDITAL", "Edital de abertura", null, new(2026, 3, 10), congela: true);

        ComposicaoDaPaginaDoCertame composicao = Montar(Encontrado(), new LeituraDosAtos([edital], falha));

        PaginaDoCertame pagina = (await composicao.ComporPorIdentificadorAsync(Identificador, CancellationToken.None)).Value!;

        pagina.Degradacao.Should().Be(esperado);
        pagina.LinhaDoTempo.Select(evento => evento.Id).Should().Equal(edital.Id);
        pagina.Nome.Should().Be("Medicina 2027", "a degradação é só da linha do tempo; o certame continua servido");
    }

    [Fact]
    public async Task Linha_do_tempo_sem_o_ato_criador_da_versao_servida_degrada()
    {
        AtoDaOrigem outro = Ato(AvisoId, "AVISO", "Aviso", null, new(2026, 3, 10));

        ComposicaoDaPaginaDoCertame composicao = Montar(Encontrado(), new LeituraDosAtos([outro], null));

        PaginaDoCertame pagina = (await composicao.ComporPorIdentificadorAsync(Identificador, CancellationToken.None)).Value!;

        pagina.Degradacao.Should().Be(MotivoDaDegradacao.CriadorAusente);
    }

    [Fact]
    public async Task Ato_que_cria_versao_mais_recente_que_o_criador_servido_degrada_como_detalhe_atrasado()
    {
        AtoDaOrigem edital = Ato(Criador, "EDITAL", "Edital de abertura", null, new(2026, 3, 10), congela: true);
        AtoDaOrigem retificacao = Ato(AvisoId, "RETIFICACAO", "Retificação", null, new(2026, 3, 10), congela: true);

        ComposicaoDaPaginaDoCertame composicao = Montar(Encontrado(), new LeituraDosAtos([edital, retificacao], null));

        PaginaDoCertame pagina = (await composicao.ComporPorIdentificadorAsync(Identificador, CancellationToken.None)).Value!;

        pagina.Degradacao.Should().Be(
            MotivoDaDegradacao.DetalheAtrasado,
            "a retificação publicada no mesmo dia ainda não chegou ao detalhe servido");
    }

    [Fact]
    public async Task Ato_posterior_que_nao_cria_versao_nao_degrada()
    {
        AtoDaOrigem edital = Ato(Criador, "EDITAL", "Edital de abertura", null, new(2026, 3, 10), congela: true);
        AtoDaOrigem aviso = Ato(AvisoId, "AVISO", "Aviso", null, new(2026, 3, 20));

        ComposicaoDaPaginaDoCertame composicao = Montar(Encontrado(), new LeituraDosAtos([edital, aviso], null));

        PaginaDoCertame pagina = (await composicao.ComporPorIdentificadorAsync(Identificador, CancellationToken.None)).Value!;

        pagina.Degradacao.Should().BeNull();
    }

    [Fact]
    public async Task Versao_anterior_ao_criador_servido_nao_degrada()
    {
        AtoDaOrigem abertura = Ato(AvisoId, "EDITAL", "Edital de abertura", null, new(2026, 3, 10), congela: true);
        AtoDaOrigem retificacao = Ato(Criador, "RETIFICACAO", "Retificação", null, new(2026, 4, 1), congela: true);

        ComposicaoDaPaginaDoCertame composicao = Montar(Encontrado(), new LeituraDosAtos([abertura, retificacao], null));

        PaginaDoCertame pagina = (await composicao.ComporPorIdentificadorAsync(Identificador, CancellationToken.None)).Value!;

        pagina.Degradacao.Should().BeNull("o detalhe já serve a versão mais recente");
    }

    [Theory]
    [InlineData("Edital de abertura", "015", "Edital de abertura nº 015", "015")]
    [InlineData("Edital de abertura", "012/2026", "Edital de abertura nº 012/2026", "012/2026")]
    [InlineData("Edital de retificação", "012/2026-R1", "Edital de retificação nº 012/2026-R1", "012/2026-R1")]
    [InlineData("Edital de abertura", " 015 ", "Edital de abertura nº 015", "015")]
    [InlineData("Edital de abertura", null, "Edital de abertura", null)]
    [InlineData("Edital de abertura", "   ", "Edital de abertura", null)]
    [InlineData(null, "015", "EDITAL nº 015", "015")]
    public async Task Titulo_do_evento_e_o_nome_do_tipo_com_o_numero_declarado_sem_compor_o_ano(
        string? tipoNome,
        string? numero,
        string tituloEsperado,
        string? numeroEsperado)
    {
        // Ano da numeração diferente do ano da data: o evento carrega o declarado, não o derivado.
        AtoDaOrigem ato = new(Criador, "EDITAL", tipoNome, 2026, numero, new(2027, 3, 10), true, null);

        ComposicaoDaPaginaDoCertame composicao = Montar(Encontrado(), new LeituraDosAtos([ato], null));

        EventoDaLinhaDoTempo evento = (await composicao.ComporPorIdentificadorAsync(Identificador, CancellationToken.None))
            .Value!.LinhaDoTempo.Single();

        evento.Titulo.Should().Be(tituloEsperado);
        evento.Numero.Should().Be(numeroEsperado);
        evento.Ano.Should().Be(2026);
        evento.Tipo.Should().Be(new TipoDoEvento("EDITAL", tipoNome ?? "EDITAL"));
    }

    [Fact]
    public async Task Descricao_do_evento_e_o_motivo_da_retificacao()
    {
        AtoDaOrigem retificacao = new(
            Criador, "RETIFICACAO", "Retificação", 2026, null, new(2026, 4, 1), true, "Correção do cronograma");

        ComposicaoDaPaginaDoCertame composicao = Montar(Encontrado(), new LeituraDosAtos([retificacao], null));

        EventoDaLinhaDoTempo evento = (await composicao.ComporPorIdentificadorAsync(Identificador, CancellationToken.None))
            .Value!.LinhaDoTempo.Single();

        evento.Descricao.Should().Be("Correção do cronograma");
        evento.Data.Should().Be(new DateOnly(2026, 4, 1));
    }

    [Fact]
    public async Task Consulta_pelo_identificador_legivel_usa_o_mesmo_contrato()
    {
        ContratoFalso contrato = new(Encontrado());
        ComposicaoDaPaginaDoCertame composicao = new(
            contrato,
            new RegistroFalso(new LeituraDosAtos([Ato(Criador, "EDITAL", "Edital", null, new(2026, 3, 10), congela: true)], null)));

        Result<PaginaDoCertame> resultado = await composicao.ComporPorIdentificadorAsync("medicina-2027", CancellationToken.None);

        resultado.IsSuccess.Should().BeTrue();
        contrato.IdentificadorPedido.Should().Be("medicina-2027");
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("Medicina-2027")]
    [InlineData("medicina 2027")]
    [InlineData("ab")]
    public async Task Identificador_fora_do_formato_e_nao_encontrado_sem_consultar_a_origem(string identificador)
    {
        ContratoFalso contrato = new(Encontrado());
        ComposicaoDaPaginaDoCertame composicao = new(contrato, new RegistroFalso(new LeituraDosAtos([], null)));

        Result<PaginaDoCertame> resultado = await composicao.ComporPorIdentificadorAsync(identificador, CancellationToken.None);

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(PaginaDoCertameErrorCodes.CertameNaoEncontrado);
        contrato.IdentificadorPedido.Should().BeNull();
    }

    [Fact]
    public async Task Edital_vigente_e_o_documento_e_a_data_do_ato_que_criou_a_versao_servida()
    {
        ComposicaoDaPaginaDoCertame composicao = Montar(
            Encontrado(new Dictionary<Guid, IReadOnlyList<DocumentoDoEvento>> { [Criador] = [Principal(EditalNoAcervo)] }),
            AtosDoEditalRetificadoComAviso());

        PaginaDoCertame pagina = (await composicao.ComporPorIdentificadorAsync(Identificador, CancellationToken.None)).Value!;

        pagina.DocumentoEditalUrl.Should().Be(EditalNoAcervo);
        pagina.DataDoAto.Should().Be(new DateOnly(2026, 3, 20), "é a data do edital vigente, não a do ato mais recente");
        pagina.LinhaDoTempo.Single(evento => evento.Id == Criador).DocumentoUrl.Should().Be(EditalNoAcervo);
        pagina.LinhaDoTempo.Where(evento => evento.Id != Criador).Select(evento => evento.DocumentoUrl)
            .Should().AllSatisfy(url => url.Should().BeNull(), "o edital do acervo é o da versão servida, e não de outro ato");
    }

    [Fact]
    public async Task Cada_evento_de_ato_que_criou_versao_traz_o_edital_daquela_versao()
    {
        Uri daAbertura = new("https://acervo.example/editais/abertura.pdf");
        Uri daPrimeira = new("https://acervo.example/editais/primeira.pdf");
        Uri daVigente = new("https://acervo.example/editais/vigente.pdf");
        ComposicaoDaPaginaDoCertame composicao = ComposicaoComTresVersoesDoEditalEUmAviso(daAbertura, daPrimeira, daVigente);

        PaginaDoCertame pagina = (await composicao.ComporPorIdentificadorAsync(Identificador, CancellationToken.None)).Value!;

        pagina.LinhaDoTempo.Single(evento => evento.Id == AberturaId).DocumentoUrl.Should().Be(daAbertura);
        pagina.LinhaDoTempo.Single(evento => evento.Id == PrimeiraRetificacaoId).DocumentoUrl.Should().Be(daPrimeira);
        pagina.LinhaDoTempo.Single(evento => evento.Id == Criador).DocumentoUrl.Should().Be(daVigente);
        pagina.LinhaDoTempo.Single(evento => evento.Id == AvisoId).DocumentoUrl.Should().BeNull(
            "ato que não criou versão de Seleção não tem edital no acervo");
    }

    [Fact]
    public async Task Cada_evento_traz_os_documentos_do_acervo_e_o_ato_sem_documento_traz_lista_vazia()
    {
        DocumentoDoEvento principal = new(PapelDoDocumento.Principal, "edital.pdf", "application/pdf", 1200, EditalNoAcervo);
        DocumentoDoEvento anexo = new(PapelDoDocumento.Anexo, "Quadro de vagas.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", 800, new Uri("https://acervo.example/anexos/quadro.docx"));
        ComposicaoDaPaginaDoCertame composicao = Montar(
            Encontrado(new Dictionary<Guid, IReadOnlyList<DocumentoDoEvento>> { [Criador] = [principal, anexo] }),
            AtosDoEditalRetificadoComAviso());

        PaginaDoCertame pagina = (await composicao.ComporPorIdentificadorAsync(Identificador, CancellationToken.None)).Value!;

        pagina.LinhaDoTempo.Single(evento => evento.Id == Criador).Documentos.Should().Equal(principal, anexo);
        pagina.LinhaDoTempo.Single(evento => evento.Id == Criador).DocumentoUrl.Should().Be(principal.Url,
            "o documentoUrl repete sempre o documento de papel principal");
        pagina.LinhaDoTempo.Single(evento => evento.Id == AberturaId).Documentos.Should().BeEmpty();
        pagina.LinhaDoTempo.Single(evento => evento.Id == AvisoId).Documentos.Should().BeEmpty("o ato avulso só ganha documentos com a sua própria publicação");
    }

    [Fact]
    public async Task Linha_do_tempo_sem_o_ato_criador_fica_sem_data_de_publicacao()
    {
        AtoDaOrigem outro = Ato(AvisoId, "AVISO", "Aviso", null, new(2026, 3, 10));

        ComposicaoDaPaginaDoCertame composicao = Montar(Encontrado(), new LeituraDosAtos([outro], null));

        PaginaDoCertame pagina = (await composicao.ComporPorIdentificadorAsync(Identificador, CancellationToken.None)).Value!;

        pagina.DataDoAto.Should().BeNull();
        pagina.DocumentoEditalUrl.Should().Be(EditalNoAcervo, "o endereço vem de Seleção e não depende da linha do tempo");
    }

    [Fact]
    public async Task Falha_de_leitura_desconhecida_e_recusada_com_o_valor_e_o_texto_da_leitura()
    {
        FalhaNaLeituraDosAtos desconhecida = (FalhaNaLeituraDosAtos)99;
        ComposicaoDaPaginaDoCertame composicao = Montar(Encontrado(), new LeituraDosAtos([], desconhecida));

        Func<Task> composicaoComFalhaDesconhecida = () => composicao.ComporPorIdentificadorAsync(Identificador, CancellationToken.None);

        ExceptionAssertions<ArgumentOutOfRangeException> excecao =
            await composicaoComFalhaDesconhecida.Should().ThrowAsync<ArgumentOutOfRangeException>();
        excecao.Which.ParamName.Should().Be("leitura");
        excecao.Which.ActualValue.Should().Be(desconhecida);
        excecao.Which.Message.Should().Contain("Falha de leitura desconhecida.");
    }

    [Fact]
    public async Task AtoSemPapelRegistrado_ConservaLinhaCompleta()
    {
        Guid desconhecido = Guid.NewGuid();
        AtoDaOrigem criador = Ato(Criador, "EDITAL", "Edital", null, new(2026, 3, 10), congela: true);
        AtoDaOrigem aviso = Ato(desconhecido, "AVISO", "Aviso", null, new(2026, 3, 11));
        ComposicaoDaPaginaDoCertame composicao = Montar(Encontrado(), new LeituraDosAtos([criador, aviso], null));
        PaginaDoCertame pagina = (await composicao.ComporPorIdentificadorAsync(Identificador, CancellationToken.None)).Value!;
        pagina.Degradacao.Should().BeNull();
        pagina.LinhaDoTempo.Select(evento => evento.Id).Should().Equal(desconhecido, Criador);
        pagina.LinhaDoTempo.Should().OnlyContain(evento => evento.Papel == null);
    }

    private static void ConferirDadosDoCertameDeSelecao(PaginaDoCertame pagina)
    {
        pagina.ProcessoSeletivoId.Should().Be(ProcessoId);
        pagina.Nome.Should().Be("Medicina 2027");
        pagina.NumeroEdital.Should().Be("012/2026");
        pagina.Situacao.Should().Be(SituacaoDaInscricao.InscricoesAbertas);
    }

    /// <summary>Edital de abertura, a retificação que criou a versão servida e um aviso posterior, na ordem da origem.</summary>
    private static LeituraDosAtos AtosDoEditalRetificadoComAviso() =>
        new(
            [
                Ato(AberturaId, "EDITAL", "Edital de abertura", "012/2026", new(2026, 3, 10), congela: true),
                Ato(Criador, "RETIFICACAO", "Retificação", "013/2026", new(2026, 3, 20), congela: true),
                Ato(AvisoId, "AVISO", "Aviso", null, new(2026, 4, 1)),
            ],
            null);

    private static ComposicaoDaPaginaDoCertame ComposicaoComTresVersoesDoEditalEUmAviso(
        Uri editalDaAbertura, Uri editalDaPrimeiraRetificacao, Uri editalVigente)
    {
        AtoDaOrigem abertura = Ato(AberturaId, "EDITAL", "Edital de abertura", "012/2026", new(2026, 3, 10), congela: true);
        AtoDaOrigem primeiraRetificacao = Ato(PrimeiraRetificacaoId, "RETIFICACAO", "Retificação", "013/2026", new(2026, 3, 15), congela: true);
        AtoDaOrigem retificacao = Ato(Criador, "RETIFICACAO", "Retificação", "014/2026", new(2026, 3, 20), congela: true);
        AtoDaOrigem aviso = Ato(AvisoId, "AVISO", "Aviso", null, new(2026, 4, 1));

        return Montar(
            Encontrado(new Dictionary<Guid, IReadOnlyList<DocumentoDoEvento>>
            {
                [AberturaId] = [Principal(editalDaAbertura)],
                [PrimeiraRetificacaoId] = [Principal(editalDaPrimeiraRetificacao)],
                [Criador] = [Principal(editalVigente)],
            }),
            new LeituraDosAtos([abertura, primeiraRetificacao, retificacao, aviso], null));
    }

    private static ConsultaDoCertame.Encontrado Encontrado(IReadOnlyDictionary<Guid, IReadOnlyList<DocumentoDoEvento>>? documentosPorAto = null) =>
        new ConsultaDoCertame.Encontrado(new CertameDaOrigem(
            ProcessoId, Criador, "Medicina 2027", "012/2026", EditalNoAcervo, documentosPorAto ?? new Dictionary<Guid, IReadOnlyList<DocumentoDoEvento>>(), SituacaoDaInscricao.InscricoesAbertas)
        {
            PapeisPorAto = new Dictionary<Guid, PapelDaPublicacao?>
            {
                [Criador] = null,
                [AberturaId] = null,
                [PrimeiraRetificacaoId] = null,
                [AvisoId] = null,
            },
        });

    private static DocumentoDoEvento Principal(Uri url) => new(PapelDoDocumento.Principal, "edital.pdf", "application/pdf", 1200, url);

    private static AtoDaOrigem Ato(
        Guid id,
        string tipoCodigo,
        string? tipoNome,
        string? numero,
        DateOnly data,
        bool congela = false) =>
        new(id, tipoCodigo, tipoNome, data.Year, numero, data, congela, null);

    private static ComposicaoDaPaginaDoCertame Montar(ConsultaDoCertame consulta, LeituraDosAtos leitura) =>
        new(new ContratoFalso(consulta), new RegistroFalso(leitura));

    private sealed class ContratoFalso(ConsultaDoCertame resposta) : IContratoPublicoDoCertame
    {
        public string? IdentificadorPedido { get; private set; }

        public Task<ConsultaDoCertame> ObterPorIdentificadorAsync(string identificador, CancellationToken cancellationToken)
        {
            IdentificadorPedido = identificador;
            return Task.FromResult(resposta);
        }
    }

    private sealed class RegistroFalso(LeituraDosAtos leitura) : IRegistroDeAtosDoCertame
    {
        public int Chamadas { get; private set; }

        public Task<LeituraDosAtos> LerAtosAsync(Guid processoSeletivoId, CancellationToken cancellationToken)
        {
            Chamadas++;
            return Task.FromResult(leitura);
        }
    }
}
