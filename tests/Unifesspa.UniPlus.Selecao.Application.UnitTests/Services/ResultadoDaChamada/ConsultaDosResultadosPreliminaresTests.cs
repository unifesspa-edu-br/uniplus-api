namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDoResultadoDaChamada;

public sealed class ConsultaDosResultadosPreliminaresTests
{
    private readonly CenarioDoResultadoDaChamada _cenario = new();
    private readonly FaseCronograma _habilitacao = FaseDeHabilitacao();

    [Fact(DisplayName = "Cada chamada sai com a fase, o número, o ciclo e o nome do resultado")]
    public async Task Listar_ComUmaChamada_DevolveOResultadoDela()
    {
        ChamadaPublicadaView chamada = _cenario.Chamar(_cenario.Publicar(new(_habilitacao)));

        ResultadoPreliminarDaChamadaDto resultado = (await ListarAsync()).Should().ContainSingle().Subject;

        resultado.FaseId.Should().Be(_habilitacao.Id);
        resultado.FaseNome.Should().Be("Habilitação");
        resultado.ChamadaId.Should().Be(chamada.ChamadaId);
        resultado.ChamadaNumero.Should().Be(1);
        resultado.Ciclo.Should().Be(1);
        resultado.Produto.Should().Be(new ProdutoDoResultadoPreliminarDto(_habilitacao.Produtos.Single().Id, NomeDoAto));
        resultado.Situacao.Codigo.Should().Be("EM_AVALIACAO");
        resultado.Situacao.Rotulo.Should().Be("Em avaliação");
    }

    [Theory(DisplayName = "A chamada está em envio até o último instante do prazo, e em avaliação depois dele")]
    [InlineData(-1, "EM_ENVIO")]
    [InlineData(0, "EM_ENVIO")]
    [InlineData(1, "EM_AVALIACAO")]
    public async Task Listar_NoFimDoEnvio_MudaASituacaoDepoisDoUltimoInstante(int segundos, string situacao)
    {
        _cenario.Chamar(_cenario.Publicar(new(_habilitacao)));
        _cenario.Agora = FimDoEnvio.AddSeconds(segundos);

        (await SituacoesAsync()).Should().Equal(situacao);
    }

    [Fact(DisplayName = "O formulário que termina depois da chamada a mantém em envio")]
    public async Task Listar_FormularioComFimPosterior_ContinuaEmEnvio()
    {
        _cenario.Chamar(_cenario.Publicar(new(_habilitacao) { Formularios = [FormularioComFim(_habilitacao, FimDoEnvio.AddDays(2))] }));
        _cenario.Agora = FimDoEnvio.AddDays(1);

        (await SituacoesAsync()).Should().Equal("EM_ENVIO");
    }

    [Fact(DisplayName = "O resultado publicado vale só para a chamada dele, mesmo com o envio aberto")]
    public async Task Listar_ResultadoDeUmaChamadaPublicado_NaoMudaAOutra()
    {
        VersaoConfiguracao versao = _cenario.Publicar(new(_habilitacao));
        _cenario.PublicarResultado(_habilitacao, _cenario.Chamar(versao));
        _cenario.Chamar(versao, numero: 2);
        _cenario.Agora = FimDoEnvio;

        (await SituacoesAsync()).Should().Equal("PUBLICADO", "EM_ENVIO");
    }

    [Fact(DisplayName = "O resultado da fase e o de uma etapa dela saem separados na mesma chamada")]
    public async Task Listar_FaseEEtapaComResultado_DevolveUmPorProduto()
    {
        EtapaProcesso etapa = EtapaComResultado();
        _cenario.Chamar(_cenario.Publicar(new(_habilitacao) { Etapas = [etapa] }));

        IReadOnlyList<ResultadoPreliminarDaChamadaDto> resultados = await ListarAsync();

        resultados.Select(static resultado => resultado.Produto.ProdutoId).Should().Equal(_habilitacao.Produtos.Single().Id, etapa.Produtos.Single().Id);
    }

    [Fact(DisplayName = "As chamadas saem pela ordem das fases e pelo número, só das fases em que a pessoa publica")]
    public async Task Listar_FaseDeOutraUnidade_FicaDeFora()
    {
        FaseCronograma matricula = Fase(Matricula, "MATRICULA", 2, Guid.CreateVersion7(), UnidadesDeTeste.Cga);
        FaseCronograma doCeps = Fase("analise", "ANALISE", 3, Guid.CreateVersion7(), UnidadesDeTeste.Ceps);
        VersaoConfiguracao versao = _cenario.Publicar(new(matricula, doCeps, _habilitacao));
        _cenario.Chamar(versao, 1, "analise");
        _cenario.Chamar(versao, 1, Matricula);
        _cenario.Chamar(versao, 2);
        _cenario.Chamar(versao, 1);

        IReadOnlyList<ResultadoPreliminarDaChamadaDto> resultados = await ListarAsync();

        resultados.Select(static resultado => (resultado.FaseId, resultado.ChamadaNumero))
            .Should().Equal((_habilitacao.Id, 1), (_habilitacao.Id, 2), (matricula.Id, 1));
    }

    [Fact(DisplayName = "A retificação posterior só muda o identificador da fase: nome e produto são os da versão da chamada")]
    public async Task Listar_RetificadaDepoisDaChamada_MantemOQueAChamadaFixou()
    {
        _cenario.Chamar(_cenario.Publicar(new(_habilitacao)));
        FaseCronograma retificada = FaseDeHabilitacao(_habilitacao.TipoFaseOrigemId);
        _cenario.Publicar(new(retificada) { NomeDoAto = "Outro nome", VigenteAPartirDe = Publicacao.AddDays(1) });

        ResultadoPreliminarDaChamadaDto resultado = (await ListarAsync()).Should().ContainSingle().Subject;

        resultado.FaseId.Should().Be(retificada.Id);
        resultado.Produto.Should().Be(new ProdutoDoResultadoPreliminarDto(_habilitacao.Produtos.Single().Id, NomeDoAto));
    }

    [Fact(DisplayName = "O resultado publicado antes da retificação continua publicado depois dela")]
    public async Task Listar_PublicadoAntesDaRetificacao_ContinuaPublicado()
    {
        _cenario.PublicarResultado(_habilitacao, _cenario.Chamar(_cenario.Publicar(new(_habilitacao))));
        _cenario.Publicar(new(FaseDeHabilitacao(_habilitacao.TipoFaseOrigemId)) { VigenteAPartirDe = Publicacao.AddDays(1) });

        (await SituacoesAsync()).Should().Equal("PUBLICADO");
    }

    [Fact(DisplayName = "A chamada excluída e a que ainda não foi publicada não aparecem")]
    public async Task Listar_ExcluidaOuFutura_NaoAparece()
    {
        VersaoConfiguracao versao = _cenario.Publicar(new(_habilitacao));
        ChamadaPublicadaView excluida = _cenario.Chamar(versao);
        ChamadaPublicadaView futura = _cenario.Chamar(versao, numero: 2);
        _cenario.Substituir(excluida, excluida with { Excluida = true });
        _cenario.Substituir(futura, futura with { PublicadaEm = _cenario.Agora.AddSeconds(1) });

        (await ListarAsync()).Should().BeEmpty();
    }

    [Theory(DisplayName = "Quem não publica em nenhuma fase recebe a mesma recusa, e cada fase é registrada em uma só chamada")]
    [InlineData(ResultadoDoAcesso.Negado, ResultadoDoAcesso.Impedido)]
    [InlineData(ResultadoDoAcesso.Impedido, ResultadoDoAcesso.Negado)]
    public async Task Listar_SemPermissaoEmNenhumaFase_RegistraAsDuasRecusas(ResultadoDoAcesso naHabilitacao, ResultadoDoAcesso naMatricula)
    {
        FaseCronograma matricula = Fase(Matricula, "MATRICULA", 2, Guid.CreateVersion7(), UnidadesDeTeste.Cga);
        _cenario.Chamar(_cenario.Publicar(new(_habilitacao, matricula)));
        Responder(_habilitacao, naHabilitacao);
        Responder(matricula, naMatricula);

        await ConferirRecusaAsync(ResultadoDaChamadaErrorCodes.NaoEncontrado);

        await ConferirRegistrosAsync((_habilitacao, naHabilitacao), (matricula, naMatricula));
        await _cenario.Chamadas.DidNotReceiveWithAnyArgs().DoProcessoAsync(default, default);
    }

    [Fact(DisplayName = "Uma fase que permite depois de uma que recusa não registra a recusa de novo")]
    public async Task Listar_PermitidaDepoisDeRecusa_NaoRegistra()
    {
        FaseCronograma matricula = Fase(Matricula, "MATRICULA", 2, Guid.CreateVersion7(), UnidadesDeTeste.Cga);
        VersaoConfiguracao versao = _cenario.Publicar(new(_habilitacao, matricula));
        _cenario.Chamar(versao, faseChave: Matricula);
        Responder(_habilitacao, ResultadoDoAcesso.Impedido);
        Responder(matricula, ResultadoDoAcesso.Permitido);

        IReadOnlyList<ResultadoPreliminarDaChamadaDto> resultados = await ListarAsync();

        resultados.Select(static resultado => resultado.FaseId).Should().Equal(matricula.Id);
        await _cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarDesfechoAsync(default!, default, default);
    }

    [Fact(DisplayName = "Quando o registro da recusa falha, a exceção sobe e nenhuma chamada é lida")]
    public async Task Listar_RegistroDaRecusaFalha_NaoLe()
    {
        _cenario.Chamar(_cenario.Publicar(new(_habilitacao)));
        _cenario.PermitirNasUnidades(UnidadesDeTeste.Ceps);
        _cenario.Verificador.RegistrarDesfechoAsync(default!, default, default).ReturnsForAnyArgs(
            Task.FromException(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("sem registro"))));

        Func<Task> listar = () => _cenario.Consulta().ListarAsync(_cenario.ProcessoId, CancellationToken.None);

        await listar.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
        await _cenario.Chamadas.DidNotReceiveWithAnyArgs().DoProcessoAsync(default, default);
        await _cenario.Processos.DidNotReceiveWithAnyArgs().ObterVersoesAsync(default, default);
        await _cenario.Atos.DidNotReceiveWithAnyArgs().ListarDoProcessoAsync(default, default);
    }

    [Fact(DisplayName = "O processo sem versão vigente recebe a mesma recusa")]
    public Task Listar_SemVersaoVigente_NaoEncontrado() => ConferirRecusaAsync(ResultadoDaChamadaErrorCodes.NaoEncontrado);

    [Fact(DisplayName = "A versão que não pode ser lida é falha própria, na vigente e na fixada pela chamada")]
    public async Task Listar_VersaoIlegivel_FalhaDaLeitura()
    {
        VersaoConfiguracao fixada = _cenario.Publicar(new(_habilitacao));
        _cenario.Chamar(fixada);
        VersaoConfiguracao vigente = _cenario.Publicar(
            new(FaseDeHabilitacao(_habilitacao.TipoFaseOrigemId)) { VigenteAPartirDe = Publicacao.AddDays(1) });

        _cenario.TornarIlegivel(fixada);
        await ConferirRecusaAsync("EnvelopeCodec.ConteudoInvalido");
        _cenario.TornarIlegivel(vigente);
        await ConferirRecusaAsync("EnvelopeCodec.ConteudoInvalido");
    }

    [Fact(DisplayName = "O número de leituras não muda com o de chamadas")]
    public async Task Listar_MuitasChamadas_MesmasLeituras()
    {
        VersaoConfiguracao versao = _cenario.Publicar(new(_habilitacao));
        foreach (int numero in Enumerable.Range(1, 10))
        {
            _cenario.Chamar(versao, numero);
        }

        (await ListarAsync()).Should().HaveCount(10);

        await _cenario.Chamadas.Received(1).DoProcessoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
        await _cenario.Processos.Received(2).ObterVersoesAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
        await _cenario.Processos.Received(1).ObterVersaoVigenteAsync(_cenario.ProcessoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        await _cenario.Atos.Received(1).ListarDoProcessoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
    }

    private async Task<IReadOnlyList<ResultadoPreliminarDaChamadaDto>> ListarAsync()
    {
        Result<IReadOnlyList<ResultadoPreliminarDaChamadaDto>> resultado = await _cenario.Consulta().ListarAsync(_cenario.ProcessoId, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!;
    }

    private async Task<IEnumerable<string>> SituacoesAsync() => (await ListarAsync()).Select(static resultado => resultado.Situacao.Codigo);

    private async Task ConferirRecusaAsync(string codigo) =>
        (await _cenario.Consulta().ListarAsync(_cenario.ProcessoId, CancellationToken.None)).Error!.Code.Should().Be(codigo);

    private void Responder(FaseCronograma fase, ResultadoDoAcesso resultado) => _cenario.Verificador
        .AvaliarAsync(PermissaoSelecao.DocumentosDaFasePublicar.Requisito, Arg.Is<ResourceContext?>(recurso => EhDaFase(recurso, fase)),
            Arg.Any<CancellationToken>())
        .Returns(chamada => DecisaoDeAcessoDeTeste.Tomada(resultado, chamada.Arg<PermissionRequirement>(), chamada.Arg<ResourceContext?>()));

    private bool EhDaFase(ResourceContext? recurso, FaseCronograma fase) =>
        recurso?.ResourceId == fase.Id && recurso.UnidadeProprietariaId == fase.UnidadeResponsavel!.OrigemId && recurso.ProcessoId == _cenario.ProcessoId;

    private async Task ConferirRegistrosAsync(params (FaseCronograma Fase, ResultadoDoAcesso Resultado)[] esperadas)
    {
        await _cenario.Verificador.Received(1).RegistrarDesfechoAsync(
            Arg.Is<IReadOnlyCollection<DecisaoDeAcesso>>(decisoes => decisoes.Count == esperadas.Length
                && decisoes.Zip(esperadas).All(par => par.First.Resultado == par.Second.Resultado
                    && EhDaFase(Recurso(par.First), par.Second.Fase))),
            IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
        await _cenario.Verificador.ReceivedWithAnyArgs(1).RegistrarDesfechoAsync(default!, default, default);
    }

    private static ResourceContext? Recurso(DecisaoDeAcesso decisao) => decisao switch
    {
        DecisaoPermitida permitida => permitida.Resource,
        DecisaoNegada negada => negada.Resource,
        _ => null,
    };
}
