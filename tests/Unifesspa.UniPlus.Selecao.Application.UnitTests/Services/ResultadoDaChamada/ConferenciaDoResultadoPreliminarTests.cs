namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDoResultadoDaChamada;

public sealed class ConferenciaDoResultadoPreliminarTests
{
    private readonly CenarioDoResultadoDaChamada _cenario = new();
    private readonly BancaRequerida _documental = BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental);
    private readonly FaseCronograma _habilitacao;

    public ConferenciaDoResultadoPreliminarTests() => _habilitacao = FaseComBancas(_documental);

    [Fact(DisplayName = "A conferência traz a política da versão da chamada e o total de pessoas, cada uma contada uma vez")]
    public async Task Obter_PessoaConvocadaDuasVezes_ContaUmaVez()
    {
        ConfiguracaoDivulgacao politica = ConfiguracaoDivulgacao.Criar([ConfiguracaoDivulgacao.NumeroInscricao], null).Value!;
        ChamadaPublicadaView chamada = _cenario.Chamar(_cenario.Publicar(new(_habilitacao) { Divulgacao = politica }));
        Guid convocadaDuasVezes = _cenario.Convocar(chamada).InscricaoId;
        _cenario.Convocar(chamada, convocadaDuasVezes);
        _cenario.Convocar(chamada);

        ConferenciaDoResultadoPreliminarDto conferencia = await ObterAsync(chamada);

        conferencia.PoliticaDeDivulgacao.Should().BeEquivalentTo(
            new PoliticaDeDivulgacaoDoResultadoDto(1, [ConfiguracaoDivulgacao.NumeroInscricao], null));
        conferencia.TotalDePessoas.Should().Be(2);
    }

    [Fact(DisplayName = "A conferência identifica a chamada, a fase, o ciclo e o resultado")]
    public async Task Obter_Existente_IdentificaOResultado()
    {
        ChamadaPublicadaView chamada = _cenario.Chamar(_cenario.Publicar(new(_habilitacao)), numero: 2);

        ConferenciaDoResultadoPreliminarDto conferencia = await ObterAsync(chamada);

        conferencia.ChamadaId.Should().Be(chamada.ChamadaId);
        conferencia.ChamadaNumero.Should().Be(2);
        conferencia.FaseNome.Should().Be("Habilitação");
        conferencia.Ciclo.Should().Be(1);
        conferencia.FimDoEnvio.Should().Be(FimDoEnvio);
        conferencia.Produto.Should().Be(new ProdutoDoResultadoPreliminarDto(ProdutoId, NomeDoAto));
    }

    [Fact(DisplayName = "Cada banca de mérito diz quantas avaliações recebeu, concluiu e quantas faltam, com zero na que nada recebeu")]
    public async Task Obter_ComAvaliacoes_ContaPorBanca()
    {
        EtapaProcesso etapa = EtapaComResultado(BancasDeTeste.DaEtapa(TipoDeBanca.Heteroidentificacao));
        VersaoConfiguracao versao = _cenario.Publicar(new(_habilitacao) { Etapas = [etapa] });
        ChamadaPublicadaView chamada = _cenario.Chamar(versao);
        _cenario.Avaliacoes.ContarPorBancaAsync(new ChamadaAvaliada(_cenario.ProcessoId, versao.Id, chamada.ChamadaId), Arg.Any<CancellationToken>())
            .Returns([new AvaliacoesDaBanca(_documental.Id, Total: 5, Concluidas: 3)]);

        (await ObterAsync(chamada)).Bancas.Should().Equal(
            new BancaDoResultadoPreliminarDto(_documental.Id, "Banca de análise documental", 5, 3, 2),
            new BancaDoResultadoPreliminarDto(etapa.Bancas.Single().Id, "Banca de heteroidentificação", 0, 0, 0));
        (await ObterAsync(chamada, etapa.Produtos.Single().Id)).Bancas.Should().ContainSingle()
            .Which.BancaId.Should().Be(etapa.Bancas.Single().Id);
    }

    [Fact(DisplayName = "Bancas do mesmo tipo saem numeradas, e com a fase ou etapa quando o tipo está em mais de uma")]
    public async Task Obter_BancasDoMesmoTipo_NomesDistintos()
    {
        EtapaProcesso etapa = EtapaComResultado(
            BancasDeTeste.DaEtapa(TipoDeBanca.AnaliseDocumental, ChaveLocal.Criar("primeira").Value!),
            BancasDeTeste.DaEtapa(TipoDeBanca.AnaliseDocumental, ChaveLocal.Criar("segunda").Value!));
        ChamadaPublicadaView chamada = _cenario.Chamar(_cenario.Publicar(new(_habilitacao) { Etapas = [etapa] }));

        (await ObterAsync(chamada)).Bancas.Select(static banca => banca.Nome).Should().Equal(
            "Banca de análise documental (Habilitação)", "Banca de análise documental 1 (Análise documental)",
            "Banca de análise documental 2 (Análise documental)");
        (await ObterAsync(chamada, etapa.Produtos.Single().Id)).Bancas.Select(static banca => banca.Nome).Should().Equal(
            "Banca de análise documental 1", "Banca de análise documental 2");
    }

    [Fact(DisplayName = "Depois do fim do envio, conta quem não enviou; o formulário da inscrição não conta e o envio em outra convocação conta")]
    public async Task Obter_DepoisDoEnvio_ContaQuemNaoEnviou()
    {
        ChamadaPublicadaView chamada = ChamadaComFormulario(FimDoEnvio);
        ConvocacaoView enviou = _cenario.Convocar(chamada);
        ConvocacaoView emOutra = _cenario.Convocar(chamada);
        ConvocacaoView soNaInscricao = _cenario.Convocar(chamada);
        _cenario.Convocar(chamada);
        _cenario.Enviar(enviou.InscricaoId, enviou.Id);
        _cenario.Enviar(emOutra.InscricaoId, Guid.CreateVersion7());
        _cenario.Enviar(soNaInscricao.InscricaoId, convocacaoId: null);

        (await ObterAsync(chamada)).SemEnvio.Should().Be(2);
    }

    [Fact(DisplayName = "Quem enviou só parte dos formulários obrigatórios da fase não concluiu o envio")]
    public async Task Obter_EnvioDeParteDosObrigatorios_ContaComoSemEnvio()
    {
        const string outroFormulario = "FORMULARIO_SOCIOECONOMICO";
        ChamadaPublicadaView chamada = _cenario.Chamar(_cenario.Publicar(new(_habilitacao)
        {
            Formularios = [FormularioComFim(_habilitacao, FimDoEnvio), FormularioComFim(_habilitacao, FimDoEnvio, outroFormulario)],
        }));
        ConvocacaoView enviouTudo = _cenario.Convocar(chamada);
        ConvocacaoView enviouParte = _cenario.Convocar(chamada);
        _cenario.Enviar(enviouTudo.InscricaoId, enviouTudo.Id);
        _cenario.Enviar(enviouTudo.InscricaoId, enviouTudo.Id, outroFormulario);
        _cenario.Enviar(enviouParte.InscricaoId, enviouParte.Id);

        (await ObterAsync(chamada)).SemEnvio.Should().Be(1);
    }

    [Fact(DisplayName = "Enquanto um formulário ainda recebe envio, a contagem de quem não enviou não vem, nem nula")]
    public async Task Obter_FormularioComFimPosterior_OmiteSemEnvio()
    {
        ChamadaPublicadaView chamada = ChamadaComFormulario(FimDoEnvio.AddDays(2));
        _cenario.Convocar(chamada);
        _cenario.Agora = FimDoEnvio.AddDays(2);

        ConferenciaDoResultadoPreliminarDto conferencia = await ObterAsync(chamada);

        conferencia.FimDoEnvio.Should().Be(FimDoEnvio.AddDays(2));
        conferencia.SemEnvio.Should().BeNull();
        JsonSerializer.SerializeToElement(conferencia, JsonSerializerOptions.Web).TryGetProperty("semEnvio", out _).Should().BeFalse();
        await _cenario.Envios.DidNotReceiveWithAnyArgs().ListarAsync(default!, default);
    }

    [Fact(DisplayName = "O prazo previsto começa agora e conta pelo calendário da versão; sem calendário que o cubra, vem nulo")]
    public async Task Obter_PrazoPrevisto_SegueOCalendario()
    {
        ChamadaPublicadaView chamada = _cenario.Chamar(_cenario.Publicar(new(_habilitacao)));
        // Sábado, 7 de março: as 48 horas úteis são as de segunda e terça, no horário de Belém.
        PrazoPrevistoDoRecursoDto esperado = new(_cenario.Agora, new DateTimeOffset(2026, 3, 11, 3, 0, 0, TimeSpan.Zero));

        (await ObterAsync(chamada)).PrazoPrevisto.Should().Be(esperado);

        CenarioDoResultadoDaChamada semCobertura = new();
        ChamadaPublicadaView outra = semCobertura.Chamar(semCobertura.Publicar(new(_habilitacao) { FimDoCalendario = new(2026, 3, 9) }));
        (await semCobertura.Conferencia().ObterAsync(new(semCobertura.ProcessoId, _habilitacao.Id, outra.ChamadaId, ProdutoId), CancellationToken.None))
            .Value!.PrazoPrevisto.Should().BeNull();
    }

    [Fact(DisplayName = "Sem reconhecer o fuso da instituição, a consulta falha em vez de omitir o prazo")]
    public async Task Obter_FusoNaoReconhecido_Falha()
    {
        ChamadaPublicadaView chamada = _cenario.Chamar(_cenario.Publicar(new(_habilitacao)));
        DomainError erro = new("ProcessoSeletivo.FusoInstitucionalNaoReconhecido", "O fuso da instituição não foi reconhecido.");
        _cenario.Fusos.Resolver().Returns(Result<TimeZoneInfo>.Failure(erro));

        (await ConsultarAsync(chamada, ProdutoId)).Error.Should().Be(erro);
    }

    [Fact(DisplayName = "Diz se a conta pode ver as pessoas pela permissão de dado sensível na unidade da fase, sem registrar acesso")]
    public async Task Obter_CapacidadeDeVerPessoas_NaoRegistra()
    {
        ChamadaPublicadaView chamada = _cenario.Chamar(_cenario.Publicar(new(_habilitacao)));

        (await ObterAsync(chamada)).ContaPodeVerPessoas.Should().BeTrue();
        _cenario.PermitirNasUnidades(UnidadesDeTeste.Ceps);
        (await ObterAsync(chamada)).ContaPodeVerPessoas.Should().BeFalse();

        await _cenario.Verificador.Received(2).PodeAsync(
            PermissaoSelecao.DadosSensiveisConsultar.Requisito,
            Arg.Is<ResourceContext>(resource => resource.UnidadeProprietariaId == UnidadesDeTeste.Cga.OrigemId), Arg.Any<CancellationToken>());
        await _cenario.Verificador.DidNotReceiveWithAnyArgs().ExigirAsync(default!, default, default);
    }

    [Fact(DisplayName = "A retificação posterior não muda as bancas, a política nem o nome do resultado da chamada")]
    public async Task Obter_DepoisDaRetificacao_SegueAVersaoDaChamada()
    {
        ChamadaPublicadaView chamada = _cenario.Chamar(_cenario.Publicar(new(_habilitacao)));
        FaseCronograma retificada = Fase(Habilitacao, "HABILITACAO", 1, _habilitacao.TipoFaseOrigemId, UnidadesDeTeste.Cga,
            BancasDeTeste.DaFase(TipoDeBanca.Heteroidentificacao));
        _cenario.Publicar(new(retificada) { VigenteAPartirDe = Publicacao.AddDays(1), NomeDoAto = "Outro nome" });

        ConferenciaDoResultadoPreliminarDto conferencia = (await _cenario.Conferencia().ObterAsync(
            new(_cenario.ProcessoId, retificada.Id, chamada.ChamadaId, ProdutoId), CancellationToken.None)).Value!;

        conferencia.PoliticaDeDivulgacao.NumeroDaVersao.Should().Be(1);
        conferencia.Produto.Nome.Should().Be(NomeDoAto);
        conferencia.Bancas.Should().ContainSingle().Which.BancaId.Should().Be(_documental.Id);
    }

    [Fact(DisplayName = "O resultado que não existe na chamada dá a recusa única, sem contar nada")]
    public async Task Obter_ProdutoInexistente_NaoEncontrado()
    {
        ChamadaPublicadaView chamada = _cenario.Chamar(_cenario.Publicar(new(_habilitacao)));

        (await ConsultarAsync(chamada, Guid.CreateVersion7())).Error.Should().Be(ResultadoDaChamadaErrors.NaoEncontrado());
        await _cenario.Avaliacoes.DidNotReceiveWithAnyArgs().ContarPorBancaAsync(default!, default);
    }

    private Guid ProdutoId => _habilitacao.Produtos.Single().Id;

    private ChamadaPublicadaView ChamadaComFormulario(DateTimeOffset fim) =>
        _cenario.Chamar(_cenario.Publicar(new(_habilitacao) { Formularios = [FormularioComFim(_habilitacao, fim)] }));

    private async Task<ConferenciaDoResultadoPreliminarDto> ObterAsync(ChamadaPublicadaView chamada, Guid? produtoId = null)
    {
        Result<ConferenciaDoResultadoPreliminarDto> resultado = await ConsultarAsync(chamada, produtoId ?? ProdutoId);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!;
    }

    private Task<Result<ConferenciaDoResultadoPreliminarDto>> ConsultarAsync(ChamadaPublicadaView chamada, Guid produtoId) =>
        _cenario.Conferencia().ObterAsync(new(_cenario.ProcessoId, _habilitacao.Id, chamada.ChamadaId, produtoId), CancellationToken.None);
}
