namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CenarioDasEntradasDaClassificacao;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.ProcessosDeTeste;

public sealed class ConfirmacaoDaImportacaoDasNotasTests
{
    private const string Edicao = "2025";
    private static readonly string[] Coletados = ["DATA_NASCIMENTO", Fator];
    private static readonly DateTimeOffset Instante = Envio.AddDays(33);
    private static readonly VagasDeclaradas Vagas = Cursos(1, [new Linha("AC", 1)], CursoA, CursoB);

    private readonly CenarioDasEntradasDaClassificacao _cenario = new() { OpcoesDeCurso = 1, DivulgaResultado = true };
    private readonly IVerificadorDeAcesso _verificador = Substitute.For<IVerificadorDeAcesso>();
    private readonly IUnitOfWork _unidade = Substitute.For<IUnitOfWork>();

    public ConfirmacaoDaImportacaoDasNotasTests()
    {
        _verificador.AvaliarAsync(default!, default!, default).ReturnsForAnyArgs(new DecisaoPermitida(null!, null!, null!));
        _cenario.Retornos.LerAsync(default!, default).ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<EvidenciasDaInscricaoDoInep>>([]));
        _cenario.Conflitos.ListarAsync(default, default, default!, default).ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<ConflitoDoRetornoDoInep>>([]));
        _cenario.Avaliacoes.ListarAsync(default, default!, default).ReturnsForAnyArgs(Task.FromResult(new AvaliacoesDaEtapaLidas([], [])));
    }

    [Theory(DisplayName = "A consulta ao INEP incompleta e o conflito sem decisão impedem a confirmação, cada um e os dois juntos")]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Confirmar_ComImpedimentos_RecusaTodosJuntos(bool consultaIncompleta, bool conflitoPendente)
    {
        Guid versao = _cenario.Publicar(Coletados);
        ResponderDoInep(versao, consultaIncompleta, conflitoPendente);

        Result<RegistroDaImportacaoConfirmada> resultado = await ConfirmarAsync(versao);

        resultado.Errors.Select(static erro => erro.Error.Code).Should().BeEquivalentTo(
        [
            .. conflitoPendente ? [CalculoDaClassificacaoErrorCodes.ConflitoDoInepPendente] : Array.Empty<string>(),
            .. consultaIncompleta ? [CalculoDaClassificacaoErrorCodes.ConsultaDoInepIncompleta] : Array.Empty<string>(),
        ]);
        resultado.Errors.Select(static erro => erro.Error.Message).Should().AllSatisfy(static mensagem => mensagem.Should().NotContain("consulta de pendências"));
        NadaGravado();
    }

    [Fact(DisplayName = "Com as inscrições em andamento, só elas impedem, sem ler nenhuma inscrição")]
    public async Task Confirmar_InscricoesEmAndamento_Recusa()
    {
        Guid versao = _cenario.Publicar(Coletados);

        Result<RegistroDaImportacaoConfirmada> resultado = await _cenario.ConfirmarAsync(versao, Envio.AddDays(30), _verificador, _unidade);

        resultado.Errors.Select(static erro => erro.Error.Code).Should().Equal(NotasDoEnemErrorCodes.InscricoesEmAndamento);
        await _cenario.Participantes.DidNotReceive().LerAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        NadaGravado();
    }

    [Fact(DisplayName = "Com as inscrições em andamento, as recusas da configuração também saem; a da 2ª opção de curso, que sozinha não impede, não sai")]
    public async Task Confirmar_InscricoesEmAndamentoERegraSemCalculo_RecusaAsDuas()
    {
        _cenario.OpcoesDeCurso = 2;
        Guid versao = _cenario.Publicar(Coletados, CandidatosDeTeste.Criterio(1, new ParametrosDesempateMaiorIdade(), "v9"));

        Result<RegistroDaImportacaoConfirmada> resultado = await _cenario.ConfirmarAsync(versao, Envio.AddDays(30), _verificador, _unidade);

        resultado.Errors.Select(static erro => erro.Error.Code).Should().Equal(
            CalculoDaClassificacaoErrorCodes.RegraSemCalculo, NotasDoEnemErrorCodes.InscricoesEmAndamento);
        resultado.Errors[0].Error.Message.Should().Contain("critério de desempate");
        NadaGravado();
    }

    [Fact(DisplayName = "No edital que não publica o resultado da classificação, a confirmação é recusada dizendo isso")]
    public async Task Confirmar_SemResultadoNoEdital_Recusa()
    {
        _cenario.DivulgaResultado = false;
        Guid versao = _cenario.Publicar(Coletados);

        Result<RegistroDaImportacaoConfirmada> resultado = await ConfirmarAsync(versao);

        resultado.Errors.Should().ContainSingle().Which.Error.Should().Be(new DomainError(
            CalculoDaClassificacaoErrorCodes.ItemSemDecisaoDeClassificacao, "O edital não prevê a publicação do resultado da classificação."));
        NadaGravado();
    }

    [Fact(DisplayName = "Sem impedimento, grava a confirmação com o resumo dos dados, sob a trava do processo")]
    public async Task Confirmar_SemImpedimento_Grava()
    {
        Guid versao = _cenario.Publicar(Coletados);

        Result<RegistroDaImportacaoConfirmada> resultado = await ConfirmarAsync(versao);

        resultado.Value!.Nova.Should().BeTrue();
        resultado.Value.Confirmacao.ConfirmadaEm.Should().Be(Instante);
        _cenario.Eventos.Should().Equal(new ImportacaoDasNotasConfirmada(_cenario.ProcessoId, resultado.Value.Confirmacao.Id));
        Gravada().ResumoDasEntradas.Should().NotBeNull();
        await _cenario.Repositorio.Received(1).TravarParaCalcularAClassificacaoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>());
        await _unidade.Received(1).SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "No edital sem resultado preliminar, a confirmação se faz pelo resultado definitivo")]
    public async Task Confirmar_SoComResultadoDefinitivo_Grava()
    {
        _cenario.ProdutosDoResultado = [ProdutoDaFase.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Definitivo)];
        Guid versao = _cenario.Publicar(Coletados);

        Result<RegistroDaImportacaoConfirmada> resultado = await ConfirmarAsync(versao);

        resultado.Value!.Nova.Should().BeTrue();
        Gravada().ResumoDasEntradas.Should().NotBeNull();
    }

    [Fact(DisplayName = "A confirmação que ainda vale é devolvida, sem gravar outra")]
    public async Task Confirmar_JaConfirmada_NaoGrava()
    {
        Guid versao = _cenario.Publicar(Coletados);
        ConfirmacaoDaImportacaoDasNotas anterior = ConfirmarAntes(versao);

        Result<RegistroDaImportacaoConfirmada> resultado = await ConfirmarAsync(versao);

        resultado.Value!.Nova.Should().BeFalse();
        resultado.Value.Confirmacao.Id.Should().Be(anterior.Id);
        NadaGravado();
    }

    [Fact(DisplayName = "A confirmação que deixou de valer por arquivo recebido depois dá lugar a outra")]
    public async Task Confirmar_AnteriorSemValor_GravaOutra()
    {
        Guid versao = _cenario.Publicar(Coletados);
        ConfirmacaoDaImportacaoDasNotas anterior = ConfirmarAntes(versao);
        _cenario.DadosDaImportacao = _cenario.DadosDaImportacao with { UltimoArquivoRecebidoEm = anterior.ConfirmadaEm.AddDays(1) };

        Result<RegistroDaImportacaoConfirmada> resultado = await ConfirmarAsync(versao);

        resultado.Value!.Nova.Should().BeTrue();
        resultado.Value.Confirmacao.Id.Should().NotBe(anterior.Id);
    }

    [Fact(DisplayName = "A nota que falta não impede confirmar, e a confirmação fica sem o resumo dos dados")]
    public async Task Confirmar_ComNotaAusente_GravaSemResumo()
    {
        Guid versao = _cenario.Publicar(Coletados);
        ResponderDoInep(versao, consultaIncompleta: false, conflitoPendente: false);

        Result<RegistroDaImportacaoConfirmada> resultado = await ConfirmarAsync(versao);

        resultado.Value!.Nova.Should().BeTrue();
        Gravada().ResumoDasEntradas.Should().BeNull();
    }

    [Fact(DisplayName = "O que o cálculo ainda não atende não impede confirmar, e a confirmação fica sem o resumo dos dados")]
    public async Task Confirmar_ComRegraSemCalculo_GravaSemResumo()
    {
        (_cenario.OpcoesDeCurso, _cenario.RemanejaAntesDaSegundaOpcao) = (2, true);
        Guid versao = _cenario.Publicar(Coletados);

        Result<RegistroDaImportacaoConfirmada> resultado = await ConfirmarAsync(versao);

        resultado.Value!.Nova.Should().BeTrue();
        Gravada().ResumoDasEntradas.Should().BeNull();
    }

    [Fact(DisplayName = "Se uma retificação passou a valer depois da decisão de acesso, a confirmação é recusada sem conferir mais nada")]
    public async Task Confirmar_VersaoMudou_Recusa()
    {
        Guid autorizada = _cenario.Publicar(Coletados);
        _cenario.Publicar(Coletados);

        Result<RegistroDaImportacaoConfirmada> resultado = await ConfirmarAsync(autorizada);

        resultado.Error!.Code.Should().Be(AtoDaBancaErrorCodes.ConfiguracaoMudou);
        NadaGravado();
    }

    [Fact(DisplayName = "Se a presidência deixou de valer enquanto o pedido esperava, a confirmação é recusada")]
    public async Task Confirmar_PresidenciaMudou_Recusa()
    {
        Guid versao = _cenario.Publicar(Coletados);
        _verificador.AvaliarAsync(default!, default!, default).ReturnsForAnyArgs(new DecisaoNegada(null!, null!, null!));

        Result<RegistroDaImportacaoConfirmada> resultado = await ConfirmarAsync(versao);

        resultado.Error!.Code.Should().Be(AtoDaBancaErrorCodes.DesignacaoMudou);
        NadaGravado();
    }

    [Fact(DisplayName = "Sem confirmação que vale, o cálculo é recusado, e a falta vem por último")]
    public async Task Conferir_SemConfirmacao_Impede()
    {
        _cenario.Publicar(Coletados);

        CalculoConferido conferido = await _cenario.ConferirAsync(Resultado.Id, Instante);

        conferido.Impedimentos(Vagas).Select(static recusa => recusa.Code).Should().Equal(CalculoDaClassificacaoErrorCodes.ImportacaoDasNotasNaoConfirmada);
        conferido.Recusas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Com a importação confirmada e tudo conferido, a correção de recurso por aplicar é a única causa que impede o cálculo")]
    public async Task Conferir_ConfirmadaComCorrecaoPorAplicar_RecusaSoPorEla()
    {
        ConfirmarAntes(_cenario.Publicar(Coletados));
        _cenario.CorrecoesPorAplicar = 1;

        CalculoConferido conferido = await _cenario.ConferirAsync(Resultado.Id, Instante);

        conferido.Entradas.Should().NotBeNull();
        conferido.Impedimentos(Vagas).Select(static recusa => recusa.Code).Should().Equal(CalculoDaClassificacaoErrorCodes.CorrecaoDeRecursoPorAplicar);
    }

    [Fact(DisplayName = "A correção de recurso por aplicar não impede confirmar o fim da importação, nem vira aviso dela")]
    public async Task Conferir_ComCorrecaoPorAplicar_NaoIncluiNaConfirmacao()
    {
        _cenario.CorrecoesPorAplicar = 2;
        _cenario.Publicar(Coletados);
        CalculoConferido conferido = await _cenario.ConferirAsync(Resultado.Id, Instante);
        conferido.CorrecaoDeRecursoPorAplicar.Should().NotBeNull();
        conferido.ImpedimentosDaConfirmacao(Vagas).Should().BeEmpty();
        conferido.AvisosDaConfirmacao(Vagas).Should().BeEmpty();
    }

    [Fact(DisplayName = "A conferência do cálculo entrega a confirmação que vale")]
    public async Task Conferir_ComConfirmacao_EntregaAConfirmacao()
    {
        ConfirmacaoDaImportacaoDasNotas anterior = ConfirmarAntes(_cenario.Publicar(Coletados));

        CalculoConferido conferido = await _cenario.ConferirAsync(Resultado.Id, Instante);

        conferido.ConfirmacaoQueVale.Should().BeSameAs(anterior);
        conferido.Impedimentos(Vagas).Should().BeEmpty();
        conferido.Entradas.Should().NotBeNull();
    }

    [Fact(DisplayName = "O processo sem a nota do ENEM não tem a confirmação cobrada")]
    public async Task Conferir_SemNotaDoEnem_NaoCobraConfirmacao()
    {
        _cenario.SemNotaDoEnem = true;
        _cenario.Publicar(Coletados);

        CalculoConferido conferido = await _cenario.ConferirAsync(Resultado.Id, Instante);

        conferido.FaltaDeConfirmacao.Should().BeNull();
        await _cenario.Confirmacoes.DidNotReceive().ObterUltimaDaEtapaAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    private Task<Result<RegistroDaImportacaoConfirmada>> ConfirmarAsync(Guid versaoAutorizada) =>
        _cenario.ConfirmarAsync(versaoAutorizada, Instante, _verificador, _unidade);

    private ConfirmacaoDaImportacaoDasNotas ConfirmarAntes(Guid versao)
    {
        ConfirmacaoDaImportacaoDasNotas anterior = ConfirmacaoDaImportacaoDasNotas.Registrar(_cenario.ProcessoId, EtapaDoEnem.Id,
            new(Guid.CreateVersion7(), versao, Guid.CreateVersion7()), new("conta-ficticia", null, Envio.AddDays(31)), resumoDasEntradas: null);
        _cenario.Confirmacoes.ObterUltimaDaEtapaAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(anterior);
        return anterior;
    }

    // A primeira inscrição espera a resposta do INEP, a segunda tem duas linhas sem decisão; sem uma coisa nem outra, falta a nota da primeira.
    private void ResponderDoInep(Guid versao, bool consultaIncompleta, bool conflitoPendente)
    {
        Guid primeira = Inscrever(versao);
        Guid segunda = Inscrever(versao);
        EvidenciasDaInscricaoDoInep[] respostas =
        [
            new(primeira, [consultaIncompleta ? EvidenciaDoRetornoDoInep.ConsultaIncompleta(2025, 0, 1) : EvidenciaDoRetornoDoInep.ComResultado(2025)]),
            new(segunda, [conflitoPendente ? EvidenciaDoRetornoDoInep.ConflitoPendente(2025) : EvidenciaDoRetornoDoInep.SemResultado(2025)]),
        ];
        _cenario.Retornos.LerAsync(default!, default).ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<EvidenciasDaInscricaoDoInep>>(respostas));
        _cenario.Conflitos.ListarAsync(default, default, default!, default).ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<ConflitoDoRetornoDoInep>>(
            conflitoPendente ? [ConflitoDe(segunda)] : []));
        _cenario.Avaliacoes.ListarAsync(default, default!, default).ReturnsForAnyArgs(Task.FromResult(new AvaliacoesDaEtapaLidas(
            [], conflitoPendente ? [new(segunda, EdicaoDoEnemDaNota.De(Edicao))] : [])));
    }

    private Guid Inscrever(Guid versao) => _cenario.Inscrever(versao, OpcoesDeCursoDaInscricao.Reidratar(CursoA, null),
        new(["AC"], []), ("DATA_NASCIMENTO", "2001-02-03"), ("EDICOES_DO_ENEM", new[] { Edicao }));

    private static ConflitoDoRetornoDoInep ConflitoDe(Guid inscricao) => new(Guid.CreateVersion7(), Guid.CreateVersion7(),
        new(inscricao, "00000002", Guid.CreateVersion7(), CursoA, null), Vigente: true, [CursoA], [], []);

    private ConfirmacaoDaImportacaoDasNotas Gravada() =>
        (ConfirmacaoDaImportacaoDasNotas)_cenario.Confirmacoes.ReceivedCalls()
            .Single(static chamada => chamada.GetMethodInfo().Name == nameof(IConfirmacoesDaImportacaoDasNotasRepository.Adicionar)).GetArguments()[0]!;

    private void NadaGravado()
    {
        _cenario.Confirmacoes.DidNotReceive().Adicionar(Arg.Any<ConfirmacaoDaImportacaoDasNotas>());
        _unidade.ReceivedCalls().Should().BeEmpty();
        _cenario.Eventos.Should().BeEmpty();
    }
}
