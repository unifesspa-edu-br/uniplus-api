namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDasPessoasDoResultado;
using static CenarioDoResultadoDaChamada;

/// <summary>A participação e as análises de cada pessoa do resultado preliminar.</summary>
public sealed class ParticipacaoDosConvocadosTests
{
    private const string ComHeteroidentificacao = "LB_PPI";
    private const string SemHeteroidentificacao = "LB_EP";

    private readonly CenarioDasPessoasDoResultado _cenario = new();
    private readonly BancaRequerida _documental = BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental);
    private readonly EtapaProcesso _etapa = EtapaComResultado(BancasDeTeste.DaEtapa(TipoDeBanca.Heteroidentificacao));
    private readonly FaseCronograma _habilitacao;
    private readonly ChamadaPublicadaView _chamada;

    public ParticipacaoDosConvocadosTests()
    {
        _habilitacao = FaseComBancas(_documental);
        _chamada = ChamarCom(BancasDaChamadaDeTeste.Convocado(ComHeteroidentificacao));
    }

    [Fact(DisplayName = "Quem só passa por uma análise, já concluída, está avaliado e não mostra a análise por que não passa")]
    public async Task Pessoa_SemOutraAnaliseDevida_Avaliada()
    {
        ConvocacaoView pessoa = _cenario.QueEnviou(_chamada, SemHeteroidentificacao);
        _cenario.Concluir(pessoa, _documental.Id, deferida: true);

        PessoaDoResultadoPreliminarDto dto = await ObterAsync();

        dto.Participacao!.Codigo.Should().Be(ParticipacaoNoResultadoPreliminar.Avaliada.Codigo());
        AnaliseDaPessoaDto analise = dto.Analises.Should().ContainSingle().Subject;
        analise.Assunto.Should().Be(CodigoComRotulo<TipoDeBanca>.De(TipoDeBanca.AnaliseDocumental));
        analise.Situacao.Codigo.Should().Be(SituacaoDaAnaliseDaPessoa.Deferida.Codigo());
        analise.Motivos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem passa por outra análise e ainda não foi à banca dela está pendente, ainda que a primeira esteja concluída")]
    public async Task Pessoa_DevidaSemEncaminhamento_Pendente()
    {
        ConvocacaoView pessoa = _cenario.QueEnviou(_chamada, ComHeteroidentificacao);
        _cenario.Concluir(pessoa, _documental.Id, deferida: false);

        await ConferirPendenteAsync(SituacaoDaAnaliseDaPessoa.Indeferida, SituacaoDaAnaliseDaPessoa.Pendente);
    }

    [Fact(DisplayName = "A avaliação que está na banca, sem parecer que vale, fica pendente e sem motivos")]
    public async Task Pessoa_SemParecerVigente_Pendente()
    {
        _cenario.Encaminhar(_cenario.QueEnviou(_chamada, SemHeteroidentificacao), _documental.Id);

        await ConferirPendenteAsync(SituacaoDaAnaliseDaPessoa.Pendente);
        (await ObterAsync()).Analises!.Single().Motivos.Should().BeEmpty();
    }

    [Fact]
    public async Task Pessoa_ComFaltaVigente_AvaliadaIndeferidaComMotivo()
    {
        Guid motivo = _cenario.Escolher(DaFase, "AUSENCIA", "Não compareceu");
        _cenario.RegistrarFalta(_cenario.QueEnviou(_chamada, SemHeteroidentificacao), _documental.Id, motivo);

        PessoaDoResultadoPreliminarDto pessoa = await ObterAsync();

        pessoa.Participacao!.Codigo.Should().Be(ParticipacaoNoResultadoPreliminar.Avaliada.Codigo());
        AnaliseDaPessoaDto analise = pessoa.Analises!.Should().ContainSingle().Subject;
        analise.Situacao.Codigo.Should().Be(SituacaoDaAnaliseDaPessoa.Indeferida.Codigo());
        analise.Motivos.Should().ContainSingle().Which.Should().BeEquivalentTo(new MotivoDaAnaliseDto("AUSENCIA", "Não compareceu", []));
    }

    [Fact]
    public async Task Pessoa_ComFaltaEOutraAnaliseDeferida_Avaliada()
    {
        ConvocacaoView pessoa = _cenario.QueEnviou(_chamada, ComHeteroidentificacao);
        FaltaVigente falta = _cenario.RegistrarFalta(pessoa, _documental.Id, null);
        _cenario.Concluir(pessoa, _etapa.Bancas.Single().Id, deferida: true);

        PessoaDoResultadoPreliminarDto resultado = await ObterAsync();

        resultado.Participacao!.Codigo.Should().Be(ParticipacaoNoResultadoPreliminar.Avaliada.Codigo());
        resultado.Analises!.Select(static analise => analise.Situacao.Codigo)
            .Should().Equal(SituacaoDaAnaliseDaPessoa.Indeferida.Codigo(), SituacaoDaAnaliseDaPessoa.Deferida.Codigo());
        resultado.Analises![0].Motivos.Should().BeEmpty();
        await _cenario.Chamadas.Agenda.Received(1).ListarFaltasVigentesAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Contains(falta.AvaliacaoId)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Pessoa_FaltaCorrigidaParaPresenca_Pendente()
    {
        _cenario.RegistrarFalta(_cenario.QueEnviou(_chamada, SemHeteroidentificacao), _documental.Id, null);
        _cenario.Chamadas.Agenda.ListarFaltasVigentesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<FaltaVigente>());

        await ConferirPendenteAsync(SituacaoDaAnaliseDaPessoa.Pendente);
    }

    [Fact(DisplayName = "Quando as respostas não permitem saber se a pessoa passa pela análise, ela fica pendente")]
    public async Task Pessoa_PassagemIndeterminada_Pendente()
    {
        ChamadaPublicadaView chamada = ChamarCom(ExibicaoDeTeste.Quando(CenarioDosDadosAnalisados.Deficiencia, Operador.Igual, "FISICA"));
        _cenario.Concluir(_cenario.QueEnviou(chamada), _documental.Id, deferida: true);

        (await ObterAsync(chamada)).Participacao!.Codigo.Should().Be(ParticipacaoNoResultadoPreliminar.Pendente.Codigo());
    }

    [Fact(DisplayName = "Depois do prazo, quem não enviou nesta convocação sai sem envio e sem análises, mesmo tendo enviado em outra")]
    public async Task Pessoa_SemEnvio_NaoTemAnalises()
    {
        _cenario.Chamadas.Convocar(_chamada);
        (await ObterAsync()).Should().BeEquivalentTo(new
        {
            Participacao = CodigoComRotulo<ParticipacaoNoResultadoPreliminar>.De(ParticipacaoNoResultadoPreliminar.SemEnvio),
            Analises = Array.Empty<AnaliseDaPessoaDto>(),
        });

        ConvocacaoView emOutra = _cenario.Chamadas.Convocados.Single();
        _cenario.Chamadas.Enviar(emOutra.InscricaoId, Guid.CreateVersion7());
        (await ObterAsync()).Participacao!.Codigo.Should().Be(ParticipacaoNoResultadoPreliminar.SemEnvio.Codigo());
    }

    [Fact(DisplayName = "Com o envio ainda aberto, quem não enviou está pendente e sem análises")]
    public async Task Pessoa_ComEnvioAberto_Pendente()
    {
        _cenario.Chamadas.Agora = FimDoEnvio;
        _cenario.Chamadas.Convocar(_chamada);

        await ConferirPendenteAsync();
    }

    [Fact(DisplayName = "O motivo de vários documentos não aceitos sai uma vez, com os itens do edital de todos; o do parecer não se repete")]
    public async Task Motivos_DosDocumentos_SemRepeticao()
    {
        Guid ilegivel = _cenario.Escolher(DaFase, "DOC_ILEGIVEL", "O documento não pode ser lido");
        Guid vencido = _cenario.Escolher(DaFase, "DOC_VENCIDO", "O documento está vencido");
        _cenario.Concluir(_cenario.QueEnviou(_chamada), _documental.Id, deferida: false, vencido,
            Documento(ResultadoDoItemDoParecer.NaoAceito, ilegivel, "9.1", "9.2"),
            Documento(ResultadoDoItemDoParecer.Aceito),
            Documento(ResultadoDoItemDoParecer.NaoAceito, ilegivel, "9.2", "9.3"));

        MotivoDaAnaliseDto motivo = (await ObterAsync()).Analises!.Single().Motivos.Should().ContainSingle().Subject;

        motivo.Should().BeEquivalentTo(new MotivoDaAnaliseDto("DOC_ILEGIVEL", "O documento não pode ser lido", ["9.1", "9.2", "9.3"]));
    }

    [Fact(DisplayName = "Sem documento não aceito, sai o motivo do parecer, com o texto que o edital deu à fase")]
    public async Task Motivos_SemDocumentoNaoAceito_OMotivoDoParecer()
    {
        Guid motivo = _cenario.Escolher(DaFase, "NAO_ATENDE", "Não atende ao edital");
        _cenario.Concluir(_cenario.QueEnviou(_chamada), _documental.Id, deferida: false, motivo, Documento(ResultadoDoItemDoParecer.Aceito));

        (await ObterAsync()).Analises!.Single().Motivos.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new MotivoDaAnaliseDto("NAO_ATENDE", "Não atende ao edital", []));
    }

    [Fact(DisplayName = "No parecer de votação, o motivo sai com os itens do edital que o parecer cita")]
    public async Task Motivos_DoParecerDeVotacao_ComOsItensDoEdital()
    {
        Guid motivo = _cenario.Escolher(DaFase, "AUTODECLARACAO", "Autodeclaração não confirmada");
        _cenario.ConcluirPorVotacao(_cenario.QueEnviou(_chamada), _documental.Id, motivo, "9.4", "9.7");

        (await ObterAsync()).Analises!.Single().Motivos.Should().ContainSingle()
            .Which.ItensDoEdital.Should().Equal("9.4", "9.7");
    }

    [Fact(DisplayName = "O resultado da etapa só mostra a análise dela")]
    public async Task Produto_DaEtapa_SoAAnaliseDela()
    {
        ConvocacaoView pessoa = _cenario.QueEnviou(_chamada, ComHeteroidentificacao);
        _cenario.Encaminhar(pessoa, _documental.Id);
        _cenario.Concluir(pessoa, _etapa.Bancas.Single().Id, deferida: true);

        PessoaDoResultadoPreliminarDto dto = await ObterAsync(_chamada, _etapa.Produtos.Single().Id);

        dto.Participacao!.Codigo.Should().Be(ParticipacaoNoResultadoPreliminar.Avaliada.Codigo());
        dto.Analises.Should().ContainSingle().Which.Assunto.Codigo.Should().Be(TipoDeBanca.Heteroidentificacao.Codigo());
    }

    [Fact(DisplayName = "Com o envio aberto, quem não enviou nem passa por análise da etapa não sai como avaliado")]
    public async Task Produto_DaEtapa_SemAnaliseESemEnvio_Pendente()
    {
        _cenario.Chamadas.Agora = FimDoEnvio;
        _cenario.Chamadas.Convocar(_chamada, modalidade: SemHeteroidentificacao);

        PessoaDoResultadoPreliminarDto dto = await ObterAsync(_chamada, _etapa.Produtos.Single().Id);

        dto.Participacao!.Codigo.Should().Be(ParticipacaoNoResultadoPreliminar.Pendente.Codigo());
        dto.Analises.Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem o edital deixa fora de toda análise do resultado aparece pendente e não aguarda encaminhamento")]
    public async Task Produto_ForaDeTodaAnalise_PendenteENaoAguarda()
    {
        _cenario.QueEnviou(_chamada, SemHeteroidentificacao);

        PessoaDoResultadoPreliminarDto dto = await ObterAsync(_chamada, _etapa.Produtos.Single().Id);

        dto.Participacao!.Codigo.Should().Be(ParticipacaoNoResultadoPreliminar.Pendente.Codigo());
        dto.Analises.Should().BeEmpty();
        (await AguardamAsync(_etapa.Produtos.Single().Id)).Should().Be(new AguardamEncaminhamentoDto(0, 0));
    }

    [Fact(DisplayName = "Quem enviou e ainda não foi à banca da análise está pendente e conta como quem aguarda encaminhamento")]
    public async Task Pessoa_ComEnvioSemBanca_PendenteEAguarda()
    {
        _cenario.QueEnviou(_chamada, SemHeteroidentificacao);

        await ConferirPendenteAsync(SituacaoDaAnaliseDaPessoa.Pendente);
        AguardamEncaminhamentoDto aguardam = await AguardamAsync(_habilitacao.Produtos.Single().Id);
        (aguardam.EsperandoBanca + aguardam.NaoDeterminado).Should().Be(1);
    }

    [Fact(DisplayName = "A retificação posterior não muda as análises que o resultado da chamada espera")]
    public async Task Retificacao_Posterior_NaoMudaAsAnalises()
    {
        _cenario.Concluir(_cenario.QueEnviou(_chamada, SemHeteroidentificacao), _documental.Id, deferida: true);
        FaseCronograma retificada = Fase(Habilitacao, "HABILITACAO", 1, _habilitacao.TipoFaseOrigemId, UnidadesDeTeste.Cga,
            BancasDeTeste.DaFase(TipoDeBanca.Heteroidentificacao));
        _cenario.Chamadas.Publicar(new(retificada) { VigenteAPartirDe = Publicacao.AddDays(1) });

        PaginaDePessoasDoResultadoDto pagina =
            (await _cenario.ListarAsync(retificada, _chamada, _habilitacao.Produtos.Single().Id)).Value!;

        pagina.Itens.Single().Analises.Should().ContainSingle().Which.Assunto.Codigo.Should().Be(TipoDeBanca.AnaliseDocumental.Codigo());
    }

    [Fact(DisplayName = "O corpo não leva texto nem autoria do parecer, e a representação em texto não mostra dado da pessoa")]
    public async Task Pessoa_Serializada_SemTextoDoParecer()
    {
        Guid motivo = _cenario.Escolher(DaFase, "NAO_ATENDE", "Não atende ao edital");
        _cenario.Concluir(_cenario.QueEnviou(_chamada), _documental.Id, deferida: false, motivo);

        PessoaDoResultadoPreliminarDto dto = await ObterAsync();

        JsonSerializer.Serialize(dto, JsonSerializerOptions.Web).Should().NotContain("Texto ");
        dto.ToString().Should().Be(nameof(PessoaDoResultadoPreliminarDto));
        dto.Analises!.Single().ToString().Should().Be(nameof(AnaliseDaPessoaDto));
        dto.Analises!.Single().Motivos.Single().ToString().Should().Be(nameof(MotivoDaAnaliseDto));
    }

    private LugarDaDecisao DaFase => LugarDaDecisao.DaFase(_habilitacao.TipoFaseOrigemId);

    private async Task<AguardamEncaminhamentoDto> AguardamAsync(Guid produtoId) =>
        (await _cenario.Chamadas.Conferencia().ObterAsync(
            new(_cenario.Chamadas.ProcessoId, _habilitacao.Id, _chamada.ChamadaId, produtoId), CancellationToken.None)).Value!.AguardamEncaminhamento!;

    private ChamadaPublicadaView ChamarCom(PredicadoDnf publicoDaEtapa)
    {
        _etapa.DefinirCondicaoDoPublico(publicoDaEtapa);
        return _cenario.Chamadas.Chamar(_cenario.Chamadas.Publicar(new(_habilitacao)
        {
            Etapas = [_etapa],
            Formularios = [FormularioComFim(_habilitacao, FimDoEnvio)],
        }));
    }

    private async Task ConferirPendenteAsync(params SituacaoDaAnaliseDaPessoa[] analises)
    {
        PessoaDoResultadoPreliminarDto pessoa = await ObterAsync();
        pessoa.Participacao!.Codigo.Should().Be(ParticipacaoNoResultadoPreliminar.Pendente.Codigo());
        pessoa.Analises!.Select(static analise => analise.Situacao.Codigo).Should().Equal(analises.Select(static analise => analise.Codigo()));
    }

    private async Task<PessoaDoResultadoPreliminarDto> ObterAsync(ChamadaPublicadaView? chamada = null, Guid? produtoId = null)
    {
        Result<PaginaDePessoasDoResultadoDto> resultado = await _cenario.ListarAsync(_habilitacao, chamada ?? _chamada, produtoId);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!.Itens.Should().ContainSingle().Subject;
    }
}
