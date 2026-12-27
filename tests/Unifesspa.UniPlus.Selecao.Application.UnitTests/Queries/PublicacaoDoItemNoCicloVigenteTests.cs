namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Mappings;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaPublicacaoDoProdutoDoEdital;

/// <summary>
/// A consulta dos itens previstos e a conferência da publicação respondem o mesmo para o ciclo vigente do item: o que a
/// consulta diz que pode sair é o que o envio aceita, e o ato registra o ciclo que a consulta mostrou.
/// </summary>
/// <remarks>
/// A ordem de registro vem do banco e vale zero para os atos montados aqui; a declaração de novo resultado de uma
/// retificação tem ordem 1, posterior a todos eles. Estes testes montam os ciclos direto, sem passar pela leitura das
/// declarações das versões.
/// </remarks>
public sealed class PublicacaoDoItemNoCicloVigenteTests
{
    private const long OrdemPosterior = 1;

    private readonly CenarioDaPublicacaoDoProdutoDoEdital _cenario = new();

    [Theory(DisplayName = "A consulta e o envio dão a mesma resposta para o item em cada ciclo")]
    [InlineData(0, false, 1, "ABERTO", true)]
    [InlineData(1, false, 1, "PUBLICADO", false)]
    [InlineData(1, true, 2, "ABERTO", true)]
    [InlineData(2, false, 2, "PUBLICADO", false)]
    public async Task ConsultaEEnvio_MesmaTabela_DaoAMesmaResposta(int publicacoes, bool declarado, int ciclo, string situacao, bool podePublicar)
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParNaMesmaFase();
        CiclosDosItensDoEdital ciclos = Ciclos(preliminar, publicacoes, declarado);

        ProdutoPrevistoDto consulta = await Consultar(preliminar, ciclos);
        ProdutoDoEditalConferido envio = await Enviar(preliminar, ciclos);

        consulta.Ciclo.Should().Be(ciclo);
        consulta.Situacao.Codigo.Should().Be(situacao);
        consulta.PodePublicar.Should().Be(podePublicar);
        ConferirQueOEnvioAcompanhaAConsulta(consulta, envio);
    }

    private static void ConferirQueOEnvioAcompanhaAConsulta(ProdutoPrevistoDto consulta, ProdutoDoEditalConferido envio)
    {
        (envio.DoItem.Count == 0).Should().Be(consulta.PodePublicar);
        if (consulta.PodePublicar)
        {
            envio.Item!.Ciclo.Should().Be(consulta.Ciclo);
        }
        else
        {
            ConferirRecusaPorJaPublicado(consulta, envio);
        }
    }

    private static void ConferirRecusaPorJaPublicado(ProdutoPrevistoDto consulta, ProdutoDoEditalConferido envio)
    {
        consulta.Impedimento!.Motivo.Codigo.Should().Be("JA_PUBLICADO");
        envio.DoItem.Should().ContainSingle().Which.Error.Code.Should().Be(AtoDoProcessoErrorCodes.ProdutoJaPublicado);
    }

    [Fact(DisplayName = "A primeira publicação do item registra o ciclo 1, sem publicação substituída")]
    public async Task Enviar_PrimeiraPublicacao_RegistraOCiclo1()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParNaMesmaFase();

        ProdutoDoEditalConferido envio = await Enviar(preliminar, Ciclos(preliminar, 0, declarado: false));

        envio.Item.Should().Be(PublicacaoDoItemDoEdital.Original(_cenario.ItensDoCronograma[preliminar.Id], 1));
    }

    [Fact(DisplayName = "O novo resultado exigido pela retificação registra o ciclo 2 ligado à publicação do ciclo 1")]
    public async Task Enviar_CicloNovoAberto_RegistraOCiclo2LigadoAoCiclo1()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParNaMesmaFase();
        CiclosDosItensDoEdital ciclos = Ciclos(preliminar, 1, declarado: true);

        ProdutoDoEditalConferido envio = await Enviar(preliminar, ciclos);

        envio.DoItem.Should().BeEmpty();
        envio.Item.Should().Be(PublicacaoDoItemDoEdital.Original(
            _cenario.ItensDoCronograma[preliminar.Id], 2, _cenario.AtosDoProcesso.Single().Id));
    }

    [Fact(DisplayName = "Com o ciclo 2 aberto, a consulta mostra o ciclo, sem ato, e a publicação do ciclo 1 como anterior")]
    public async Task Consultar_CicloNovoAberto_MostraAPublicacaoAnterior()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParNaMesmaFase();
        CiclosDosItensDoEdital ciclos = Ciclos(preliminar, 1, declarado: true);

        ProdutoPrevistoDto consulta = await Consultar(preliminar, ciclos);

        consulta.Ato.Should().BeNull();
        consulta.Correcoes.Should().BeEmpty();
        consulta.PublicacoesAnteriores.Select(a => a.Id).Should().Equal(_cenario.AtosDoProcesso.Select(a => a.Id));
    }

    [Fact(DisplayName = "Com o ciclo 2 publicado, o ato é o do ciclo 2 e liga à publicação do ciclo 1, que fica como anterior")]
    public async Task Consultar_Ciclo2Publicado_MostraOAtoEALigacao()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParNaMesmaFase();
        CiclosDosItensDoEdital ciclos = Ciclos(preliminar, 2, declarado: false);
        AtoDoProcesso primeira = _cenario.AtosDoProcesso[0];
        AtoDoProcesso segunda = _cenario.AtosDoProcesso[1];

        ProdutoPrevistoDto consulta = await Consultar(preliminar, ciclos);

        consulta.Ato!.Id.Should().Be(segunda.Id);
        consulta.Ato.CicloDoItem.Should().Be(2);
        consulta.Ato.PublicacaoSubstituidaId.Should().Be(primeira.Id);
        consulta.PublicacoesAnteriores.Should().ContainSingle().Which.Id.Should().Be(primeira.Id);
        consulta.PublicacoesAnteriores[0].CicloDoItem.Should().Be(1);
    }

    [Fact(DisplayName = "O definitivo espera o novo preliminar exigido pela retificação, na consulta e no envio, com mensagem própria")]
    public async Task Definitivo_PreliminarComCicloNovoAberto_EsperaOCicloNovo()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParNaMesmaFase();
        CiclosDosItensDoEdital ciclos = Ciclos(preliminar, 1, declarado: true);

        ProdutoPrevistoDto consulta = await Consultar(definitivo, ciclos);
        ProdutoDoEditalConferido envio = await Enviar(definitivo, ciclos);

        consulta.PodePublicar.Should().BeFalse();
        consulta.Impedimento!.Motivo.Codigo.Should().Be("PRELIMINAR_NAO_PUBLICADO");
        consulta.Impedimento.Mensagem.Should().Contain("novo resultado preliminar da mesma matéria, exigido pela retificação");
        FieldError recusa = envio.DoItem.Should().ContainSingle().Subject;
        recusa.Error.Code.Should().Be(AtoDoProcessoErrorCodes.PreliminarNaoPublicado);
        recusa.Error.Message.Should().Be(consulta.Impedimento.Mensagem);
    }

    [Fact(DisplayName = "O definitivo sem nenhum preliminar publicado recebe a mensagem do primeiro ciclo")]
    public async Task Definitivo_PreliminarNuncaPublicado_RecebeAMensagemDoPrimeiroCiclo()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParNaMesmaFase();

        ProdutoPrevistoDto consulta = await Consultar(definitivo, Ciclos(preliminar, 0, declarado: false));

        consulta.Impedimento!.Mensagem.Should().Be(
            "O resultado definitivo só pode ser publicado depois do preliminar da mesma matéria, que ainda não foi publicado.");
    }

    [Theory(DisplayName = "O definitivo sai quando o preliminar do ciclo vigente já foi publicado")]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Definitivo_PreliminarDoCicloVigentePublicado_PodeSair(int publicacoes)
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _cenario.ParNaMesmaFase();
        CiclosDosItensDoEdital ciclos = Ciclos(preliminar, publicacoes, declarado: false);

        ProdutoPrevistoDto consulta = await Consultar(definitivo, ciclos);
        ProdutoDoEditalConferido envio = await Enviar(definitivo, ciclos);

        consulta.PodePublicar.Should().BeTrue();
        envio.DoItem.Should().BeEmpty();
    }

    [Fact(DisplayName = "A leitura monta os ciclos com os atos do processo")]
    public async Task Ler_AtosDoProcesso_MontaOsCiclos()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParNaMesmaFase();
        AtoDoProcesso publicado = _cenario.Publicado(Materia, preliminar.Id);

        Result<CiclosDosItensDoEdital> leitura = await new LeituraDosCiclosDosItens(_cenario.Atos, new DeclaracoesDeCicloNovoDasVersoes(_cenario.Processos, _cenario.Codecs))
            .LerAsync(_cenario.ProcessoId, 1, CancellationToken.None);

        leitura.Value!.CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(_cenario.ItensDoCronograma[preliminar.Id].Chave)).Publicacao.Should().BeSameAs(publicado);
    }

    [Fact(DisplayName = "O ato do ciclo 2 mostra o ciclo e a publicação que substitui; a correção não mostra nenhum")]
    public void ToDto_MostraOCicloEAPublicacaoSubstituida()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParNaMesmaFase();
        IdentidadeDoItemDoEdital item = _cenario.ItensDoCronograma[preliminar.Id];
        Guid substituida = Guid.CreateVersion7();
        Dictionary<Guid, DocumentoAPublicar> documentos = new() { [_cenario.Principal.Id] = _cenario.Principal };

        AtoDoProcessoDto original = AtoDoProcessoMapping.ToDto(AtoDe(PublicacaoDoItemDoEdital.Original(item, 2, substituida)), documentos);
        AtoDoProcessoDto correcao = AtoDoProcessoMapping.ToDto(AtoDe(PublicacaoDoItemDoEdital.Correcao(item), original.Id), documentos);

        (original.CicloDoItem, original.PublicacaoSubstituidaId).Should().Be((2, substituida));
        (correcao.CicloDoItem, correcao.PublicacaoSubstituidaId).Should().Be((null, null));
    }

    [Fact]
    public async Task ItensPublicados_PublicacaoComChamada_IncluiItem()
    {
        (ProdutoDaFase preliminar, _) = _cenario.ParNaMesmaFase();
        IdentidadeDoItemDoEdital item = _cenario.ItensDoCronograma[preliminar.Id];
        ContextoDaPublicacao contexto = new(Guid.NewGuid(), Guid.NewGuid());
        AtoDoProcesso ato = AtoDe(PublicacaoDoItemDoEdital.Original(item, 1, contexto: contexto));
        ConfiguracaoVigente vigente = await Vigente();

        CadeiasDosProdutosPrevistos.De([ato]).ItensPublicados(vigente.Configuracao).Should().Contain(item);
    }

    [Fact(DisplayName = "A consulta diz que a convocação de uma fase em chamadas só sai com a chamada, e o comando a recusa pelo mesmo motivo")]
    public async Task Convocacao_FaseEmChamadas_ConsultaEComandoImpedem()
    {
        ProdutoDaFase convocacao = ProdutoDaFase.Criar(Materia, null);
        _cenario.Cronograma(Fase("HABILITACAO", 1, convocacao));
        CiclosDosItensDoEdital ciclos = new(CadeiasDosProdutosPrevistos.De([]), []);

        ProdutoPrevistoDto consultado = await Consultar(convocacao, ciclos);
        ProdutoDoEditalConferido enviado = await Enviar(convocacao, ciclos);

        consultado.PodePublicar.Should().BeFalse();
        consultado.Impedimento!.Motivo.Codigo.Should().Be("PUBLICADO_COM_A_CHAMADA");
        enviado.DoItem.Should().ContainSingle().Which.Error.Code.Should().Be(AtoDoProcessoErrorCodes.PublicadoComAChamada);
    }

    private AtoDoProcesso AtoDe(PublicacaoDoItemDoEdital publicacao, Guid? corrige = null) =>
        AtoDoProcesso.Registrar(
            new NovoAtoDoProcesso(
                Guid.CreateVersion7(), _cenario.ProcessoId, Materia, "Resultado da homologação", "1/2027", DataDoAto, "Diretor do CEPS",
                "ceps", "psm-medicina-2027", _cenario.Principal.Id, [], PublicacaoDoItem: publicacao,
                AtoCorrigidoId: corrige, MotivoDaCorrecao: corrige is null ? null : "Erro de digitação"),
            Agora).Value!;

    // Publica o preliminar `publicacoes` vezes, uma por ciclo, e declara novo resultado depois da última publicação.
    private CiclosDosItensDoEdital Ciclos(ProdutoDaFase preliminar, int publicacoes, bool declarado)
    {
        AtoDoProcesso? anterior = null;
        for (int ciclo = 1; ciclo <= publicacoes; ciclo++)
        {
            anterior = _cenario.Publicado(Materia, preliminar.Id, ciclo, anterior);
        }

        IdentidadeDoItemDoEdital item = _cenario.ItensDoCronograma[preliminar.Id];

        return new(CadeiasDosProdutosPrevistos.De(_cenario.AtosDoProcesso), declarado ? [new CicloNovoDeclaradoNaVersao(item, OrdemPosterior)] : []);
    }

    private async Task<ConfiguracaoVigente> Vigente() =>
        (await new ConfiguracaoVigenteDoProcesso(_cenario.Processos, _cenario.Codecs)
            .LerAsync(_cenario.ProcessoId, Agora, CancellationToken.None)).Value!;

    private async Task<ProdutoPrevistoDto> Consultar(ProdutoDaFase produto, CiclosDosItensDoEdital ciclos)
    {
        ConfiguracaoVigente vigente = await Vigente();
        ProdutosPrevistosDoProcessoDto projetado = ProjecaoDosProdutosPrevistos.Projetar(new(
            CenarioDosProdutosPrevistos.NomeDoProcesso, vigente, ciclos, new HashSet<string>([Materia], StringComparer.Ordinal), AtoDoProcessoDto, new RecursosContraOsPreliminares(new Dictionary<Guid, PrazoDeRecurso>(), new HashSet<Guid>(), new Dictionary<Guid, int>(), Agora), new HashSet<Guid>(), static _ => null),
            new(AlcancaOProcessoInteiro: true, [], []));

        return projetado.Fases.SelectMany(f => f.Produtos).Single(p => p.Id == produto.Id);
    }

    private async Task<ProdutoDoEditalConferido> Enviar(ProdutoDaFase produto, CiclosDosItensDoEdital ciclos)
    {
        ConfiguracaoVigente vigente = await Vigente();
        ProjecaoDosProdutosPrevistos.Declarado declarado = ProjecaoDosProdutosPrevistos.ProdutoDeclarado(vigente.Configuracao, produto.Id)!;

        return await _cenario.Conferencia().ConferirItemAsync(
            _cenario.Comando(produto.Id),
            new CorrecaoPedida(SituacaoDaCorrecaoPedida.SemCorrecao, null),
            new InstanteDoComando(Agora, DataDoAto),
            new ItemDeclaradoPelaVersaoVigente(vigente, declarado, ciclos),
            [],
            CancellationToken.None);
    }

    private AtoDoProcessoDto AtoDoProcessoDto(AtoDoProcesso ato) =>
        new(ato.Id, ato.TipoCodigo, ato.TipoNome, ato.Numero, ato.DataDoAto, ato.PublicadoEm, ato.Assinante, ato.AtoCorrigidoId,
            ato.MotivoDaCorrecao, ato.CicloDoItem, ato.PublicacaoSubstituidaId, PoliticaDeDivulgacaoConfirmada: false,
            new DocumentoDoAtoDto(_cenario.Principal.Id, "lista.pdf", null, "application/pdf", null), []);
}
