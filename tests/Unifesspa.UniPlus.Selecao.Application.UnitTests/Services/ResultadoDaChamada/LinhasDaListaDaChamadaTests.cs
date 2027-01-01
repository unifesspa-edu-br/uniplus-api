namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDoResultadoDaChamada;

public sealed class LinhasDaListaDaChamadaTests
{
    private readonly Guid _inscricao = Guid.NewGuid();

    [Fact]
    public async Task Montar_ComFalta_InformaIndeferidaComMotivo()
    {
        UmaConvocada montagem = UmaConvocadaNaAnaliseDocumental();
        montagem.Enviar();
        Guid motivo = montagem.Cenario.Escolher(montagem.Lugar, "AUSENCIA", "Não compareceu");
        montagem.Cenario.RegistrarFalta(montagem.Convocado, montagem.Banca.Id, motivo);

        AnaliseNaLista analise = await AnaliseDocumentalAsync(montagem);

        analise.Situacao.Should().Be(SituacaoDaAnaliseNaLista.Indeferida);
        analise.Motivos.Should().ContainSingle().Which.Descricao.Should().Be("Não compareceu");
    }

    [Fact]
    public async Task Montar_SemEnvio_InformaIndeferidaComMotivoDoEdital()
    {
        UmaConvocada montagem = UmaConvocadaNaAnaliseDocumental();
        montagem.Cenario.Escolher(montagem.Lugar, MotivoSemEnvio());

        AnaliseNaLista analise = await AnaliseDocumentalAsync(montagem);

        analise.Situacao.Should().Be(SituacaoDaAnaliseNaLista.Indeferida);
        analise.Motivos.Should().ContainSingle().Which.Should().Be(new MotivoNaLista("Não enviou os documentos", []));
    }

    [Fact]
    public async Task Montar_DecisaoDivididaFavoravel_InformaDeferidaSemMotivo()
    {
        UmaConvocada montagem = UmaConvocadaNaAnaliseDocumental();
        montagem.Enviar();
        Guid motivo = montagem.Cenario.Escolher(montagem.Lugar, "DOCUMENTO", "Documento não aceito");
        montagem.Cenario.Concluir(montagem.Convocado, montagem.Banca.Id, deferida: true, motivoId: null,
            CenarioDasPessoasDoResultado.Documento(ResultadoDoItemDoParecer.NaoAceito, motivo));

        AnaliseNaLista analise = await AnaliseDocumentalAsync(montagem);

        analise.Situacao.Should().Be(SituacaoDaAnaliseNaLista.Deferida);
        analise.Motivos.Should().BeEmpty();
    }

    [Fact]
    public void Analise_ComPareceresDoMesmoTipo_ReuneMotivosDosIndeferimentos()
    {
        SituacaoDoConvocado pessoa = Pessoa([
            Analise(SituacaoDaAnaliseDaPessoa.Indeferida, new MotivoDaAnaliseDto("MOTIVO", "Documento inválido", ["1.1"])),
            Analise(SituacaoDaAnaliseDaPessoa.Indeferida, new MotivoDaAnaliseDto("MOTIVO", "Documento vencido", ["2.1"])),
        ]);

        AnaliseNaLista resultado = LinhasDaListaDaChamada.Analise(pessoa, TipoDeBanca.AnaliseDocumental, [new("Falta", [])]);

        resultado.Situacao.Should().Be(SituacaoDaAnaliseNaLista.Indeferida);
        resultado.Motivos.Select(static item => item.Descricao).Should().Equal("Documento inválido", "Documento vencido");
        resultado.Motivos.SelectMany(static item => item.ItensDoEdital).Should().Equal("1.1", "2.1");
    }

    [Fact]
    public void Analise_SemAnaliseDaPessoa_InformaSemAvaliacao()
    {
        SituacaoDoConvocado pessoa = new(ParticipacaoNoResultadoPreliminar.Avaliada, []);

        AnaliseNaLista resultado = LinhasDaListaDaChamada.Analise(pessoa, TipoDeBanca.Heteroidentificacao, [new("Falta", [])]);

        resultado.Situacao.Should().Be(SituacaoDaAnaliseNaLista.SemAvaliacao);
        resultado.Motivos.Should().BeEmpty();
    }

    [Fact]
    public void Analise_AnaliseSemSituacao_LancaErroSemIdentificacao()
    {
        SituacaoDoConvocado pessoa = Pessoa([Analise(SituacaoDaAnaliseDaPessoa.Pendente)]);

        Action executar = () => LinhasDaListaDaChamada.Analise(pessoa, TipoDeBanca.AnaliseDocumental, [new("Falta", [])]);

        executar.Should().Throw<InvalidOperationException>().Which.Message.Should().NotContain(_inscricao.ToString());
    }

    [Fact]
    public async Task Montar_ResultadoDeUmaEtapa_TrazSoAsAnalisesDela()
    {
        CenarioDasPessoasDoResultado cenario = new();
        FaseCronograma fase = FaseComBancas();
        BancaDaEtapa daEtapa = BancasDeTeste.DaEtapa(TipoDeBanca.Heteroidentificacao);
        EtapaProcesso comResultado = EtapaComResultado(daEtapa);
        (ChamadaPublicadaView chamada, ConvocacaoView convocado) = Convocar(
            cenario, fase, comResultado, OutraEtapa(BancasDeTeste.DaEtapa(TipoDeBanca.Entrevista)));
        cenario.Chamadas.Enviar(convocado.InscricaoId, convocado.Id);
        cenario.Concluir(convocado, daEtapa.Id, deferida: true);

        IReadOnlyList<LinhaDaListaDaChamada> linhas = await MontarAsync(cenario, fase, chamada, convocado, comResultado.Produtos.Single().Id);

        linhas.Single().Analises.Select(static item => item.Banca).Should().Equal(TipoDeBanca.Heteroidentificacao);
    }

    [Fact]
    public async Task Montar_AnaliseQueNaoDecideOMerito_NaoViraColuna()
    {
        CenarioDasPessoasDoResultado cenario = new();
        BancaRequerida entrevista = BancasDeTeste.DaFase(TipoDeBanca.Entrevista);
        FaseCronograma fase = FaseComBancas(entrevista, BancasDeTeste.DaFase(
            TipoDeBanca.PreAnaliseDocumental, ChaveLocal.Criar("pre_analise").Value!, PapelDaBanca.ConfereEPedeReenvio));
        (ChamadaPublicadaView chamada, ConvocacaoView convocado) = Convocar(cenario, fase);
        cenario.Chamadas.Enviar(convocado.InscricaoId, convocado.Id);
        cenario.Concluir(convocado, entrevista.Id, deferida: true);

        IReadOnlyList<LinhaDaListaDaChamada> linhas = await MontarAsync(cenario, fase, chamada, convocado);

        linhas.Single().Analises.Select(static item => item.Banca).Should().Equal(TipoDeBanca.Entrevista);
    }

    [Fact]
    public async Task Montar_SemEnvioEmResultadoSemAnaliseDocumental_AcrescentaAAnaliseDocumental()
    {
        CenarioDasPessoasDoResultado cenario = new();
        FaseCronograma fase = FaseComBancas();
        EtapaProcesso etapa = EtapaComResultado(BancasDeTeste.DaEtapa(TipoDeBanca.Heteroidentificacao));
        (ChamadaPublicadaView chamada, ConvocacaoView convocado) = Convocar(cenario, fase, etapa);

        IReadOnlyList<LinhaDaListaDaChamada> linhas = await MontarAsync(cenario, fase, chamada, convocado, etapa.Produtos.Single().Id);

        linhas.Single().Analises.Select(static item => item.Banca)
            .Should().Equal(TipoDeBanca.AnaliseDocumental, TipoDeBanca.Heteroidentificacao);
    }

    private static (ChamadaPublicadaView Chamada, ConvocacaoView Convocado) Convocar(
        CenarioDasPessoasDoResultado cenario, FaseCronograma fase, params EtapaProcesso[] etapas)
    {
        Guid curso = Guid.CreateVersion7();
        ConfiguracaoDaVersaoDeTeste declarada = new(fase) { Etapas = etapas, Formularios = [FormularioComFim(fase, FimDoEnvio)] };
        VersaoConfiguracao versao = cenario.Chamadas.Publicar(declarada);
        cenario.Chamadas.ComOfertas(versao, declarada, OfertasDeTeste.DistribuicaoDoCurso(curso, "Física", "AC"));
        ChamadaPublicadaView chamada = cenario.Chamadas.Chamar(versao);
        return (chamada, cenario.Chamadas.ConvocarNosCursos(chamada, curso).Single());
    }

    private static EtapaProcesso OutraEtapa(params BancaDaEtapa[] bancas)
    {
        EtapaProcesso etapa = CenarioDosProdutosPrevistos.EtapaComChave("outra_etapa", 2, "Entrevista", "HABILITACAO");
        etapa.DefinirBancas(bancas);
        return etapa;
    }

    private static UmaConvocada UmaConvocadaNaAnaliseDocumental()
    {
        CenarioDasPessoasDoResultado cenario = new();
        BancaRequerida banca = BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental);
        FaseCronograma fase = FaseComBancas(banca);
        Guid curso = Guid.CreateVersion7();
        ChamadaPublicadaView chamada = cenario.Chamadas.ChamarComOfertas(fase, (curso, "Física"));
        return new(cenario, fase, banca, chamada, cenario.Chamadas.ConvocarNosCursos(chamada, curso).Single());
    }

    private static async Task<AnaliseNaLista> AnaliseDocumentalAsync(UmaConvocada montagem)
    {
        IReadOnlyList<LinhaDaListaDaChamada> linhas = await MontarAsync(montagem.Cenario, montagem.Fase, montagem.Chamada, montagem.Convocado);
        return linhas.Single().Analises.Single(static item => item.Banca == TipoDeBanca.AnaliseDocumental);
    }

    private static MotivoDeDecisao MotivoSemEnvio() => MotivoDeDecisao.Criar(new CamposDoMotivo(TipoMotivoDeDecisao.AnaliseDocumental.Codigo(),
        "SEM_ENVIO", "Não enviou os documentos", SubclassificacaoDaAnaliseDocumental.SemEnvio.Codigo(), SentidoDoMotivo.Desfavoravel)).Value!;

    private static async Task<IReadOnlyList<LinhaDaListaDaChamada>> MontarAsync(
        CenarioDasPessoasDoResultado cenario, FaseCronograma fase, ChamadaPublicadaView chamada, ConvocacaoView convocado, Guid? produtoId = null)
    {
        Result<ChamadaLocalizada> localizada = await cenario.Chamadas.Localizacao().LocalizarAsync(
            cenario.Chamadas.ProcessoId, fase.Id, chamada.ChamadaId, produtoId ?? fase.Produtos.Single().Id, cenario.Chamadas.Agora, CancellationToken.None);
        IInscricaoRepository inscricoes = Substitute.For<IInscricaoRepository>();
        inscricoes.ObterResumosAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<DadosPessoaisLidosNaListagem>(), Arg.Any<CancellationToken>())
            .Returns([new ResumoDaInscricaoDoProcesso(convocado.InscricaoId, "123", SituacaoInscricao.Enviada, Guid.NewGuid(), null, null, null, null, null)]);
        LinhasDaListaDaChamada servico = new(inscricoes, cenario.Participacao(), cenario.LeituraDosPareceres());
        Result<IReadOnlyList<LinhaDaListaDaChamada>> linhas = await servico.MontarAsync(localizada.Value!, CancellationToken.None);
        return linhas.Value!;
    }

    private static SituacaoDoConvocado Pessoa(IReadOnlyList<AnaliseDaPessoaDto> analises) =>
        new(ParticipacaoNoResultadoPreliminar.Avaliada, analises);

    private static AnaliseDaPessoaDto Analise(SituacaoDaAnaliseDaPessoa situacao, params MotivoDaAnaliseDto[] motivos) =>
        new(CodigoComRotulo<TipoDeBanca>.De(TipoDeBanca.AnaliseDocumental), CodigoComRotulo<SituacaoDaAnaliseDaPessoa>.De(situacao), motivos);

    private sealed record UmaConvocada(CenarioDasPessoasDoResultado Cenario, FaseCronograma Fase, BancaRequerida Banca,
        ChamadaPublicadaView Chamada, ConvocacaoView Convocado)
    {
        internal LugarDaDecisao Lugar => LugarDaDecisao.DaFase(Fase.TipoFaseOrigemId);

        internal void Enviar() => Cenario.Chamadas.Enviar(Convocado.InscricaoId, Convocado.Id);
    }
}
