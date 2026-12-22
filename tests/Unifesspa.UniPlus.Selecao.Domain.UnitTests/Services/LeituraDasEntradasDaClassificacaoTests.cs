namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CenarioDasEntradasDaClassificacao;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

/// <summary>
/// O que a classificação lê das inscrições enviadas (ADR-0196): a versão vigente diz quais dados o cálculo usa, e o valor de
/// cada um vem da versão que a inscrição fixou e do último comprovante.
/// </summary>
public sealed class LeituraDasEntradasDaClassificacaoTests
{
    private static readonly string[] ColetaCompleta = ["DATA_NASCIMENTO", Fator];
    private static readonly OpcoesDeCursoDaInscricao DuasOpcoes = OpcoesDeCursoDaInscricao.Reidratar(CursoA, CursoB);
    private static readonly CodigosDeModalidadeDaInscricao Modalidades = new(["AC", "LB_PPI"], ["AC"]);

    private static readonly CriterioDesempate PorIdoso = Criterio(1, new ParametrosDesempateIdoso(60));

    private readonly CenarioDasEntradasDaClassificacao _cenario = new();

    [Fact(DisplayName = "Cada inscrição traz as duas opções, as modalidades de cada uma, as edições do ENEM, o nascimento e o dado do Fator")]
    public async Task LerAsync_InscricaoCompleta_MontaAEntrada()
    {
        Guid versao = _cenario.Publicar(ColetaCompleta, PorAreas(), PorIdade());
        Guid id = _cenario.Inscrever(versao, DuasOpcoes, Modalidades,
            ("DATA_NASCIMENTO", "2001-02-03"), (Fator, true), ("EDICOES_DO_ENEM", new[] { "2025", "2023", "2025" }));

        DadosDaInscricaoNoCalculo lida = (await LerAsync()).Inscricoes.Should().ContainSingle().Subject;

        lida.InscricaoId.Should().Be(id);
        lida.NumeroInscricao.Should().Be("00000001");
        lida.Opcoes.Should().Be(DuasOpcoes);
        lida.ModalidadesPorOferta[CursoA].Should().BeEquivalentTo(["AC", "LB_PPI"]);
        lida.ModalidadesPorOferta[CursoB].Should().BeEquivalentTo(["AC"]);
        lida.Edicoes.Select(static edicao => edicao.Ano).Should().Equal(2023, 2025);
        lida.DataDeNascimento.Should().Be(new DateOnly(2001, 2, 3));
        lida.Dados.Should().ContainSingle().Which.Value.Valor!.Value.GetBoolean().Should().BeTrue();
    }

    [Fact(DisplayName = "A edição do ENEM gravada em forma que não é código interrompe a leitura, sem mostrar o valor")]
    public async Task LerAsync_EdicaoQueNaoECodigo_InterrompeSemMostrarOValor()
    {
        _cenario.Inscrever(_cenario.Publicar(ColetaCompleta), DuasOpcoes, Modalidades, ("EDICOES_DO_ENEM", 2025));

        Func<Task> ler = LerAsync;

        (await ler.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("edição do ENEM").And.NotContain("2025");
    }

    [Fact(DisplayName = "A pergunta opcional sem resposta fica como não informada")]
    public async Task LerAsync_PerguntaOpcionalEmBranco_NaoInformado()
    {
        _cenario.Inscrever(_cenario.Publicar(ColetaCompleta), DuasOpcoes, Modalidades, ("DATA_NASCIMENTO", "2001-02-03"));

        (await LerAsync()).Inscricoes[0].Dados[Fator].Estado.Should().Be(EstadoDado.NaoInformado);
    }

    [Fact(DisplayName = "A pergunta que só a versão vigente tem fica indeterminada para quem se inscreveu antes dela, sem dar o Fator")]
    public async Task LerAsync_PerguntaNovaNaVigente_IndeterminadaParaQuemFixouAAnterior()
    {
        Guid anterior = _cenario.Publicar(["DATA_NASCIMENTO"]);
        Guid vigente = _cenario.Publicar(ColetaCompleta);
        Guid antiga = _cenario.Inscrever(anterior, DuasOpcoes, Modalidades, ("DATA_NASCIMENTO", "2001-02-03"));
        Guid nova = _cenario.Inscrever(vigente, DuasOpcoes, Modalidades, ("DATA_NASCIMENTO", "2001-02-03"), (Fator, true));

        EntradasDaClassificacao lidas = await LerAsync();

        lidas.Inscricoes.Single(i => i.InscricaoId == antiga).Dados[Fator].Estado.Should().Be(EstadoDado.Indeterminado);
        lidas.Inscricoes.Single(i => i.InscricaoId == nova).Dados[Fator].Estado.Should().Be(EstadoDado.Resolvido);
    }

    [Fact(DisplayName = "A faixa etária que o desempate compara e a inscrição não gravou é calculada e volta para ser gravada")]
    public async Task LerAsync_FaixaEtariaNaoGravada_CalculaEDevolve()
    {
        Guid id = _cenario.Inscrever(_cenario.Publicar(ColetaCompleta, PorIdoso), DuasOpcoes, Modalidades, ("DATA_NASCIMENTO", "1960-01-10"));

        EntradasDaClassificacao lidas = await LerAsync();

        lidas.Inscricoes[0].Dados["FAIXA_ETARIA"].Valor!.Value.GetInt32().Should().Be(66);
        lidas.CalculadosAGravar.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { InscricaoId = id, DadoCodigo = "FAIXA_ETARIA", DataDeReferencia = DataDaFaixaEtaria });
    }

    [Fact(DisplayName = "A faixa etária já gravada prevalece e não volta para ser gravada")]
    public async Task LerAsync_FaixaEtariaGravada_Prevalece()
    {
        Guid id = _cenario.Inscrever(_cenario.Publicar(ColetaCompleta, PorIdoso), DuasOpcoes, Modalidades, ("DATA_NASCIMENTO", "1960-01-10"));
        _cenario.Gravar(id, "FAIXA_ETARIA", 65);

        EntradasDaClassificacao lidas = await LerAsync();

        lidas.Inscricoes[0].Dados["FAIXA_ETARIA"].Valor!.Value.GetInt32().Should().Be(65);
        lidas.CalculadosAGravar.Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem escolheu um curso só, num processo de duas opções, traz as modalidades desse curso apenas")]
    public async Task LerAsync_UmaOpcaoSo_TrazSoAOfertaEscolhida()
    {
        _cenario.Inscrever(_cenario.Publicar(ColetaCompleta), OpcoesDeCursoDaInscricao.Reidratar(CursoB, null), new(["AC"], []), ("DATA_NASCIMENTO", "2001-02-03"));

        EntradasDaClassificacao lidas = await LerAsync();

        lidas.Inscricoes[0].ModalidadesPorOferta.Keys.Should().Equal(CursoB);
        ConferenciaDasEntradasDaClassificacao.InscricoesSemModalidade(lidas.Inscricoes).Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem enviou com duas opções e indicou o curso da lista de espera mantém tudo depois que a retificação passa a admitir uma só")]
    public async Task LerAsync_RetificacaoParaUmaOpcao_MantemAsOpcoesEnviadas()
    {
        OpcoesDeCursoDaInscricao enviadas = OpcoesDeCursoDaInscricao.Reidratar(CursoA, CursoB, CursoB);
        Guid comDuasOpcoes = _cenario.Publicar(ColetaCompleta);
        _cenario.OpcoesDeCurso = 1;
        _cenario.Publicar(ColetaCompleta);
        _cenario.Inscrever(comDuasOpcoes, enviadas, Modalidades, ("DATA_NASCIMENTO", "2001-02-03"));

        DadosDaInscricaoNoCalculo lida = (await LerAsync()).Inscricoes.Single();

        lida.Opcoes.Should().Be(enviadas);
        lida.ModalidadesPorOferta.Keys.Should().BeEquivalentTo([CursoA, CursoB]);
    }

    [Fact(DisplayName = "Sem edição do ENEM indicada, a lista de edições fica vazia, e sem comprovante cada curso escolhido fica sem modalidade")]
    public async Task LerAsync_SemEdicaoNemComprovante_FicamVazios()
    {
        Guid id = _cenario.Inscrever(_cenario.Publicar(ColetaCompleta), DuasOpcoes, null, ("DATA_NASCIMENTO", "2001-02-03"));

        EntradasDaClassificacao lidas = await LerAsync();

        lidas.Inscricoes[0].Edicoes.Should().BeEmpty();
        lidas.Inscricoes[0].ModalidadesPorOferta.Should().HaveCount(2).And.OnlyContain(static oferta => oferta.Value.Count == 0);
        ConferenciaDasEntradasDaClassificacao.InscricoesSemModalidade(lidas.Inscricoes).Should().Equal(id);
    }

    [Fact(DisplayName = "Uma versão que não se lê recusa a leitura inteira, e não só as inscrições dela")]
    public async Task LerAsync_UmaVersaoIlegivel_RecusaTudo()
    {
        Guid ilegivel = _cenario.PublicarSemLeitura();
        _cenario.Inscrever(_cenario.Publicar(ColetaCompleta), DuasOpcoes, Modalidades);
        _cenario.Inscrever(ilegivel, DuasOpcoes, Modalidades);

        Result<EntradasDaClassificacao> lidas = await _cenario.LerAsync();

        lidas.Error!.Code.Should().Be("Teste.VersaoIlegivel");
    }

    [Fact(DisplayName = "Com homologação das inscrições declarada, a leitura para antes de ler qualquer inscrição")]
    public async Task LerAsync_ComHomologacao_Interrompe()
    {
        _cenario.Publicar(ColetaCompleta, homologa: true);

        Func<Task> ler = _cenario.LerAsync;

        await ler.Should().ThrowAsync<InvalidOperationException>().WithMessage("*homologação das inscrições*");
        await _cenario.Participantes.DidNotReceiveWithAnyArgs().LerAsync(default, default);
    }

    [Fact(DisplayName = "A inscrição enviada sem número interrompe a leitura, com mensagem que só a identifica")]
    public async Task LerAsync_SemNumero_InterrompeSemDadoPessoal()
    {
        Guid id = _cenario.Inscrever(_cenario.Publicar(ColetaCompleta), DuasOpcoes, Modalidades, ("DATA_NASCIMENTO", "2001-02-03"));
        _cenario.RetirarONumero(id);

        Func<Task> ler = _cenario.LerAsync;

        await ler.Should().ThrowAsync<InvalidOperationException>().WithMessage($"A inscrição enviada {id} está sem número.");
    }

    [Fact(DisplayName = "As entradas em texto só dizem quantas são")]
    public async Task ToString_NaoMostraDadoPessoal()
    {
        _cenario.Inscrever(_cenario.Publicar(ColetaCompleta), DuasOpcoes, Modalidades, ("DATA_NASCIMENTO", "2001-02-03"));

        (await LerAsync()).ToString().Should().Be("EntradasDaClassificacao: 1 inscrições");
    }

    private async Task<EntradasDaClassificacao> LerAsync()
    {
        Result<EntradasDaClassificacao> lidas = await _cenario.LerAsync();
        lidas.IsSuccess.Should().BeTrue(lidas.Error?.Message);
        return lidas.Value!;
    }
}
