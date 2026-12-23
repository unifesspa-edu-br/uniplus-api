namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa.CenarioDosDadosAnalisados;
using static Unifesspa.UniPlus.Testes.Compartilhado.ExigenciaDaEtapaDeTeste;

/// <summary>
/// Quem é designada e tem as três permissões só revela o campo que a etapa da banca analisa naquela pessoa, na versão fixada no
/// cadastro que a banca recebeu daquela convocação. O resto responde o erro do campo inexistente, sem decisão registrada.
/// </summary>
public sealed class CampoAnalisadoPelaBancaTests
{
    private const string Modalidade = "LB_PPI";

    private static readonly PredicadoDnf Convocada = BancasDaChamadaDeTeste.Convocado(Modalidade);
    private static readonly PredicadoDnf ConvocadaEParda = ExibicaoDeTeste.QuandoTodas(
        (BancasDaChamadaDeTeste.ModalidadeDaConvocacao, Operador.Igual, Modalidade), (CorOuRaca, Operador.Igual, "PARDA"));

    private readonly CenarioDosDadosAnalisados _cenario = new CenarioDosDadosAnalisados()
        .Responder(Cpf, PersonasDeTeste.FernandaDrumond.Valor).Responder(CorOuRaca, "PARDA").Responder(Deficiencia, "FISICA")
        .Responder(Cid, "CID de teste").Responder(Escola, "PUBLICA")
        .ComMembro("mae", "MAE", "1980-05-10").ComMembro("irmao", "IRMAO", "2015-05-10");

    private readonly Guid _convocacao = Guid.CreateVersion7();
    private readonly UnidadeDaFase _fase = new(Guid.CreateVersion7(), Guid.CreateVersion7());
    private readonly BancaDaEtapa _banca = BancasDaChamadaDeTeste.Banca("banca", TipoDeBanca.AnaliseDocumental);
    private readonly DecisoesDeAcessoDeTeste _persona;
    private readonly CadastrosRecebidosDeTeste _cadastros;

    public CampoAnalisadoPelaBancaTests()
    {
        _persona = new DecisoesDeAcessoDeTeste("erick.araujo", PermissaoSelecao.AvaliacoesConsultar,
            PermissaoSelecao.DadosIdentificadoresConsultar, PermissaoSelecao.DadosIdentificadoresRevelar).DesignadaA(_banca.Id);
        _cadastros = new(_cenario);
    }

    [Theory(DisplayName = "A análise documental revela só o que as condições das exigências dela citam: cor ou raça e CID, de exigência que a banca não abre, não saem")]
    [InlineData(Escola, true)]
    [InlineData(CorOuRaca, false)]
    [InlineData(Cid, false)]
    [InlineData(Deficiencia, true)]
    [InlineData(Cpf, false)]
    public async Task AnaliseDocumental(string dado, bool revela)
    {
        EtapaProcesso analise = BancasDaChamadaDeTeste.Etapa(1, Convocada, _banca);
        EtapaProcesso heteroidentificacao = BancasDaChamadaDeTeste.Etapa(2, ConvocadaEParda, BancasDaChamadaDeTeste.Banca("outra", TipoDeBanca.Heteroidentificacao));
        Receber(_cenario.Publicar([analise, heteroidentificacao],
            Exigir(analise.Id, ClassificacaoDeProtecao.Pessoal, (Escola, "PUBLICA"), (Deficiencia, "FISICA")),
            Exigir(analise.Id, ClassificacaoDeProtecao.Sensivel),
            Exigir(heteroidentificacao.Id, ClassificacaoDeProtecao.Sensivel, (CorOuRaca, "PARDA"), (Cid, "CID de teste"))));

        await ConferirAsync(analise, dado, null, revela);
    }

    [Theory(DisplayName = "A heteroidentificação revela só o que o público e as exigências dela declaram")]
    [InlineData(BancasDaChamadaDeTeste.ModalidadeDaConvocacao, true)]
    [InlineData(CorOuRaca, true)]
    [InlineData(Escola, true)]
    [InlineData(Deficiencia, false)]
    [InlineData(Cid, false)]
    [InlineData(Cpf, false)]
    public async Task Heteroidentificacao(string dado, bool revela)
    {
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, ConvocadaEParda, _banca);
        Receber(_cenario.Publicar([etapa],
            Exigir(etapa.Id, ClassificacaoDeProtecao.Sensivel, (Escola, "PUBLICA")),
            Exigir(null, ClassificacaoDeProtecao.Sensivel, (Deficiencia, "FISICA"))));

        await ConferirAsync(etapa, dado, null, revela);
    }

    [Fact(DisplayName = "A exigência que não se aplica à pessoa não abre o dado que ela cita")]
    public async Task ExigenciaQueNaoSeAplica_NaoRevela()
    {
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, null, _banca);
        Receber(_cenario.Publicar([etapa], Exigir(etapa.Id, ClassificacaoDeProtecao.Sensivel, (Deficiencia, "VISUAL"))));

        await ConferirAsync(etapa, Deficiencia, null, revela: false);
    }

    [Theory(DisplayName = "O campo do membro da família só se revela na ocorrência em que a exigência se aplica")]
    [InlineData("mae", CandidatoComoMembro.DadoParentesco, true)]
    [InlineData("irmao", CandidatoComoMembro.DadoParentesco, false)]
    [InlineData(null, CandidatoComoMembro.DadoParentesco, false)]
    [InlineData("mae", NomeDoMembro, false)]
    [InlineData("mae", IdadeDoMembro.Nascimento, false)]
    public async Task MembroDaFamilia(string? ocorrencia, string dado, bool revela)
    {
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, null, _banca);
        Receber(_cenario.Publicar([etapa],
            PorMembro(Familia, etapa.Id, ClassificacaoDeProtecao.Pessoal, (CandidatoComoMembro.DadoParentesco, "MAE"))));

        await ConferirAsync(etapa, dado, ocorrencia, revela);
    }

    [Theory(DisplayName = "O dado que explica um documento aberto só para conferir também se revela")]
    [InlineData(Deficiencia, true)]
    [InlineData(Cid, false)]
    public async Task DocumentoSoParaConferir(string dado, bool revela)
    {
        EtapaProcesso preAnalise = EtapasComPreAnaliseDeTeste.PreAnalise(2);
        EtapaProcesso analise = BancasDaChamadaDeTeste.Etapa(1, Convocada, _banca);
        EtapasComPreAnaliseDeTeste.LigarAPreAnalise(analise, preAnalise);
        EtapaProcesso biopsicossocial = EtapasComPreAnaliseDeTeste.ComBanca(TipoDeBanca.AvaliacaoBiopsicossocial, 3, preAnalise);
        Receber(_cenario.Publicar([analise, preAnalise, biopsicossocial],
            Exigir(biopsicossocial.Id, ClassificacaoDeProtecao.Sensivel, (Deficiencia, "FISICA"))));

        await ConferirAsync(analise, dado, null, revela);
    }

    [Fact(DisplayName = "Sem cadastro na banca, nada se revela e nenhuma resposta é lida")]
    public async Task SemCadastroNaBanca_NaoRevela()
    {
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, ConvocadaEParda, _banca);
        Guid versao = _cenario.Publicar([etapa]);
        _cadastros.Receber(Guid.CreateVersion7(), new CadastroDaInscricao(_convocacao, versao, Modalidade));

        await ConferirAsync(etapa, CorOuRaca, null, revela: false);
        await NaoLeuRespostasAsync();
    }

    [Fact(DisplayName = "Vale a versão fixada no cadastro, mesmo depois de outra publicada")]
    public async Task VersaoDoCadastro_Prevalece()
    {
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, null, _banca);
        Receber(_cenario.Publicar([etapa], Exigir(etapa.Id, ClassificacaoDeProtecao.Pessoal, (Escola, "PUBLICA"))));
        _cenario.Publicar([etapa], Exigir(etapa.Id, ClassificacaoDeProtecao.Sensivel, (Deficiencia, "FISICA")));

        await ConferirAsync(etapa, Escola, null, revela: true);
        _persona.Verificador.ClearReceivedCalls();
        await ConferirAsync(etapa, Deficiencia, null, revela: false);
    }

    [Fact(DisplayName = "A etapa que, na versão do cadastro, não tem a banca, ou que não existe nela, não abre nada")]
    public async Task BancaOuEtapaForaDaVersao_NaoRevela()
    {
        EtapaProcesso semABanca = BancasDaChamadaDeTeste.Etapa(1, ConvocadaEParda);
        EtapaProcesso foraDaVersao = BancasDaChamadaDeTeste.Etapa(2, ConvocadaEParda, _banca);
        Receber(_cenario.Publicar([semABanca]));

        await ConferirAsync(semABanca, CorOuRaca, null, revela: false);
        await ConferirAsync(foraDaVersao, CorOuRaca, null, revela: false);
        await NaoLeuRespostasAsync();
    }

    [Fact(DisplayName = "Com mais de uma convocação na banca, só vale o que se analisa na convocação pedida, na modalidade dela")]
    public async Task DuasConvocacoes_ValeAPedida()
    {
        Guid outra = Guid.CreateVersion7();
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, ConvocadaEParda, _banca);
        Guid versao = _cenario.Publicar([etapa]);
        _cadastros.Receber(_banca.Id, new CadastroDaInscricao(outra, versao, "AC"), new CadastroDaInscricao(_convocacao, versao, Modalidade));

        await ConferirAsync(etapa, CorOuRaca, null, revela: false, outra);
        await ConferirAsync(etapa, CorOuRaca, null, revela: true);
    }

    [Fact(DisplayName = "Cada convocação segue a versão da configuração do cadastro dela")]
    public async Task DuasConvocacoes_CadaUmaNaVersaoDela()
    {
        Guid outra = Guid.CreateVersion7();
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, null, _banca);
        Guid primeira = _cenario.Publicar([etapa], Exigir(etapa.Id, ClassificacaoDeProtecao.Pessoal, (Escola, "PUBLICA")));
        Guid segunda = _cenario.Publicar([etapa], Exigir(etapa.Id, ClassificacaoDeProtecao.Sensivel, (Deficiencia, "FISICA")));
        _cadastros.Receber(_banca.Id, new CadastroDaInscricao(outra, primeira, Modalidade), new CadastroDaInscricao(_convocacao, segunda, Modalidade));

        await ConferirAsync(etapa, Escola, null, revela: false);
        await ConferirAsync(etapa, Deficiencia, null, revela: false, outra);
        await ConferirAsync(etapa, Deficiencia, null, revela: true);
    }

    [Fact(DisplayName = "A convocação que a banca não recebeu não revela nada, e nenhuma resposta é lida")]
    public async Task ConvocacaoNaoRecebida_NaoRevela()
    {
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, ConvocadaEParda, _banca);
        Receber(_cenario.Publicar([etapa]));

        await ConferirAsync(etapa, CorOuRaca, null, revela: false, Guid.CreateVersion7());
        await NaoLeuRespostasAsync();
    }

    [Theory(DisplayName = "O CPF do familiar se revela na pessoa do grupo que o pergunta, e não na de outro grupo")]
    [InlineData("3", "3", true)]
    [InlineData("1", "1", true)]
    [InlineData("3", "1", false)]
    [InlineData("3", null, false)]
    public async Task CpfDeFamiliar(string idDoDependente, string? ocorrencia, bool revela)
    {
        string cpf = PersonasDeTeste.KevinCarvalho.Valor;
        _cenario.ComMembro("1", "MAE", "1980-05-10").ComMembro("2", "IRMAO", "2015-05-10").ComDependente(idDoDependente, cpf);
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, null, _banca);
        Receber(_cenario.Publicar([etapa],
            PorMembro(Familia, etapa.Id, ClassificacaoDeProtecao.Pessoal, (CandidatoComoMembro.DadoParentesco, "MAE")),
            PorMembro(Dependentes, etapa.Id, ClassificacaoDeProtecao.Identificador, (CpfDoDependente, cpf))));

        await ConferirAsync(etapa, CpfDoDependente, ocorrencia, revela);
    }

    [Fact(DisplayName = "Quem não pode consultar a avaliação tem a negativa registrada, sem que se leia resposta da pessoa")]
    public async Task SemConsultarAAvaliacao_NaoLeResposta()
    {
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, ConvocadaEParda, _banca);
        Receber(_cenario.Publicar([etapa]));
        DecisoesDeAcessoDeTeste kevin = new("kevin.carvalho", PermissaoSelecao.DadosIdentificadoresConsultar, PermissaoSelecao.DadosIdentificadoresRevelar);

        (await Servico(kevin, etapa).DecidirAsync(Alvo(etapa, CorOuRaca, null), CancellationToken.None)).Error!.Code.Should().Be("Inscricao.CampoNaoEncontrado");

        await kevin.Verificador.ReceivedWithAnyArgs(1).ExigirAsync(default!, default, default);
        await NaoLeuRespostasAsync();
    }

    [Fact(DisplayName = "A permissão que chega entre a consulta e a decisão não revela o campo que não foi conferido")]
    public async Task PermissaoQueChegaDepois_NaoRevela()
    {
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, ConvocadaEParda, _banca);
        Receber(_cenario.Publicar([etapa]));
        _persona.Verificador.PodeAsync(PermissaoSelecao.AvaliacoesConsultar.Requisito).ReturnsForAnyArgs(ResultadoDoAcesso.Negado);

        Result<VinculoDaInscricao> resultado = await Servico(_persona, etapa).DecidirAsync(Alvo(etapa, Cpf, null), CancellationToken.None);

        resultado.Error!.Code.Should().Be("Inscricao.CampoNaoEncontrado");
    }

    private void Receber(Guid versaoId) => _cadastros.Receber(_banca.Id, new CadastroDaInscricao(_convocacao, versaoId, Modalidade));

    private async Task ConferirAsync(EtapaProcesso etapa, string dado, string? ocorrencia, bool revela, Guid? convocacaoId = null)
    {
        AcessoARevelacaoPelaBanca servico = Servico(_persona, etapa);
        AlvoDaRevelacaoPelaBanca alvo = Alvo(etapa, dado, ocorrencia) with { ConvocacaoId = convocacaoId ?? _convocacao };

        (await servico.PodeAsync(alvo, CancellationToken.None)).Should().Be(revela);
        Result<VinculoDaInscricao> resultado = await servico.DecidirAsync(alvo, CancellationToken.None);

        resultado.IsSuccess.Should().Be(revela);
        if (revela) return;
        resultado.Error!.Code.Should().Be("Inscricao.CampoNaoEncontrado");
        await _persona.NaoExigiuNadaAsync();
        await _persona.NaoAvaliouNadaAsync();
        await _persona.NaoRegistrouNadaAsync();
    }

    private Task<IReadOnlyList<Unifesspa.UniPlus.Selecao.Application.Abstractions.RespostasLidas>> NaoLeuRespostasAsync() =>
        _cenario.Respostas.DidNotReceiveWithAnyArgs().LerAsync(default!, default!, default);

    private AlvoDaRevelacaoPelaBanca Alvo(EtapaProcesso etapa, string dado, string? ocorrencia) =>
        new(_cenario.ProcessoId, _fase.FaseId, etapa.Id, _banca.Id, _cenario.InscricaoId, _convocacao, dado, ocorrencia);

    private AcessoARevelacaoPelaBanca Servico(DecisoesDeAcessoDeTeste persona, EtapaProcesso etapa)
    {
        IUnidadeDaFaseNaVersaoVigente fases = Substitute.For<IUnidadeDaFaseNaVersaoVigente>();
        fases.DaEtapaAsync(_cenario.ProcessoId, etapa.Id, Arg.Any<CancellationToken>()).Returns(_fase);
        _cenario.Processos.ObterUnidadeENomeAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>())
            .Returns(new UnidadeENomeDoProcesso(DecisoesDeAcessoDeTeste.UnidadeDona, "Processo de teste"));
        _cenario.Inscricoes.ObterVinculoAsync(_cenario.InscricaoId, Arg.Any<CancellationToken>())
            .Returns(new VinculoDaInscricao(_cenario.InscricaoId, _cenario.ProcessoId, SituacaoInscricao.Enviada, Guid.CreateVersion7(), null, null));
        return new(persona.Verificador, _cenario.Processos, _cenario.Inscricoes, fases, _cadastros.DadosAnalisados());
    }
}
