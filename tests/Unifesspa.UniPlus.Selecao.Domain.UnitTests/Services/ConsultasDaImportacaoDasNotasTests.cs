namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CenarioDasEntradasDaClassificacao;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.ProcessosDeTeste;

public sealed class ConsultasDaImportacaoDasNotasTests
{
    private const string Edicao = "2025";
    private static readonly string[] Coletados = ["DATA_NASCIMENTO", Fator];
    private static readonly DateTimeOffset ConfirmadaEm = Envio.AddDays(33);
    private static readonly DateTimeOffset LogoDepois = ConfirmadaEm.AddMinutes(1);
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private readonly CenarioDasEntradasDaClassificacao _cenario = new()
    {
        OpcoesDeCurso = 1,
        DivulgaResultado = true,
        EdicoesDoEdital = [Edicao],
    };

    private readonly IVerificadorDeAcesso _verificador = Substitute.For<IVerificadorDeAcesso>();

    public ConsultasDaImportacaoDasNotasTests()
    {
        // O padrão do substituto é "permitido": cada teste parte do acesso às duas coisas e tira o que quer provar.
        Conceder(importar: true, consultarClassificacao: true);
        _cenario.Retornos.LerAsync(default!, default).ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<EvidenciasDaInscricaoDoInep>>([]));
        _cenario.Conflitos.ListarAsync(default, default, default!, default).ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<ConflitoDoRetornoDoInep>>([]));
        _cenario.Avaliacoes.ListarAsync(default, default!, default).ReturnsForAnyArgs(Task.FromResult(new AvaliacoesDaEtapaLidas([], [])));
        _cenario.EdicoesDoEnem.ResumirAsync(default, default, default!, default).ReturnsForAnyArgs(static chamada =>
            (IReadOnlyList<ResumoDaEdicaoDoEnem>)[.. chamada.ArgAt<IReadOnlyCollection<string>>(2)
                .Select(static edicao => new ResumoDaEdicaoDoEnem(edicao, 2, new(Guid.CreateVersion7(), Envio.AddDays(31), 2, 3), 2, 0))]);
    }

    [Theory(DisplayName = "Poder confirmar é a resposta do ponto de decisão à permissão de importar, sem registrar acesso")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ContaPodeConfirmar(bool pode)
    {
        Conceder(importar: pode, consultarClassificacao: true);

        SituacaoDaImportacaoDasNotasDto situacao = await ConsultarAsync(_cenario.Publicar(Coletados));

        situacao.ContaPodeConfirmar.Should().Be(pode);
        situacao.ConferidoEm.Should().Be(LogoDepois);
        await _verificador.DidNotReceive().ExigirAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "O item do resultado só vem a quem pode consultar a classificação; sem a permissão, o campo não existe na resposta")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ProdutoId(bool pode)
    {
        Conceder(importar: true, consultarClassificacao: pode);

        SituacaoDaImportacaoDasNotasDto situacao = await ConsultarAsync(_cenario.Publicar(Coletados));

        situacao.Calculo.ProdutoId.Should().Be(pode ? Resultado.Id : null);
        JsonSerializer.SerializeToElement(situacao, Web).GetProperty("calculo").TryGetProperty("produtoId", out _).Should().Be(pode);
    }

    [Fact(DisplayName = "Antes de confirmar, sem confirmação, nada impede e o cálculo está impedido só pela falta dela, que não é aviso")]
    public async Task AntesDeConfirmar()
    {
        SituacaoDaImportacaoDasNotasDto situacao = await ConsultarAsync(_cenario.Publicar(Coletados));

        situacao.Confirmacao.Should().BeNull();
        situacao.Impedimentos.Should().BeEmpty();
        situacao.Avisos.Should().BeEmpty();
        situacao.Calculo.Situacao.Codigo.Should().Be("CALCULO_IMPEDIDO");
        situacao.Calculo.CalculoId.Should().BeNull();
    }

    [Fact(DisplayName = "Depois de confirmar, a confirmação vale e o cálculo está em andamento")]
    public async Task DepoisDeConfirmar()
    {
        Guid versao = _cenario.Publicar(Coletados);
        ConfirmacaoDaImportacaoDasNotas confirmacao = Confirmar(versao);

        SituacaoDaImportacaoDasNotasDto situacao = await ConsultarAsync(versao);

        situacao.Confirmacao.Should().Be(new UltimaConfirmacaoDaImportacaoDasNotasDto(confirmacao.Id, ConfirmadaEm, true, null));
        situacao.Calculo.Situacao.Codigo.Should().Be("EM_ANDAMENTO");
    }

    [Theory(DisplayName = "A confirmação que deixou de valer diz por quê")]
    [InlineData(MotivoDaConfirmacaoSemValor.ArquivoRecebidoDepois, "ARQUIVO_RECEBIDO_DEPOIS")]
    [InlineData(MotivoDaConfirmacaoSemValor.ConflitoDecididoDepois, "CONFLITO_DECIDIDO_DEPOIS")]
    [InlineData(MotivoDaConfirmacaoSemValor.EnvioGeradoDepois, "ENVIO_GERADO_DEPOIS")]
    [InlineData(MotivoDaConfirmacaoSemValor.InscricoesReabertas, "INSCRICOES_REABERTAS")]
    public async Task ConfirmacaoSemValor(MotivoDaConfirmacaoSemValor motivo, string codigo)
    {
        Guid versao = _cenario.Publicar(Coletados);
        Confirmar(versao);
        RegistrarDepoisDaConfirmacao(motivo);

        SituacaoDaImportacaoDasNotasDto situacao = await ConsultarAsync(versao);

        situacao.Confirmacao!.Vale.Should().BeFalse();
        situacao.Confirmacao.MotivoDeNaoValer!.Codigo.Should().Be(codigo);
        situacao.Calculo.Situacao.Codigo.Should().Be("CALCULO_IMPEDIDO");
    }

    [Fact(DisplayName = "Com as inscrições em andamento, há o impedimento, avisos e consulta completa são nulos e nenhuma inscrição é lida")]
    public async Task InscricoesEmAndamento()
    {
        Guid versao = _cenario.Publicar(Coletados);
        _cenario.Participantes.ContarAsync(default, default).ReturnsForAnyArgs(7);

        SituacaoDaImportacaoDasNotasDto situacao = await ConsultarAsync(versao, Envio.AddDays(29));

        situacao.Impedimentos.Select(static causa => causa.Codigo).Should().Equal(NotasDoEnemErrorCodes.InscricoesEmAndamento);
        situacao.Avisos.Should().BeNull();
        situacao.Resumo.Should().BeEquivalentTo(new ResumoDaImportacaoDasNotasDto(
            7, [new(Edicao, 3, 2, ConsultaCompleta: null, ConflitosSemDecisao: 0)], null, 0, 0));
        await _cenario.Participantes.DidNotReceive().LerAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Faltando uma parte do retorno, o conflito sem decisão continua contado, e quem não tem resultado fica sem número")]
    public async Task ParteFaltandoEConflito()
    {
        Guid versao = _cenario.Publicar(Coletados);
        Guid esperando = Inscrever(versao);
        Guid emConflito = Inscrever(versao);
        Responder((esperando, EvidenciaDoRetornoDoInep.ConsultaIncompleta(2025, 2, 3)),
            (emConflito, EvidenciaDoRetornoDoInep.ConsultaIncompleta(2025, 2, 3)));
        ResponderConflitos(Conflito(emConflito, decidido: false));

        SituacaoDaImportacaoDasNotasDto situacao = await ConsultarAsync(versao);

        situacao.Impedimentos.Select(static causa => causa.Codigo).Should().Equal(CalculoDaClassificacaoErrorCodes.ConsultaDoInepIncompleta);
        situacao.Resumo.Should().BeEquivalentTo(new ResumoDaImportacaoDasNotasDto(
            2, [new(Edicao, 3, 2, ConsultaCompleta: false, ConflitosSemDecisao: 1)], null, 0, 1));
    }

    [Fact(DisplayName = "A inscrição com um curso decidido e outro não conta só como sem decisão, e impede a confirmação")]
    public async Task UmCursoDecididoEOutroNao()
    {
        _cenario.OpcoesDeCurso = 2;
        Guid versao = _cenario.Publicar(Coletados);
        Guid inscricao = Inscrever(versao, CursoB);
        Responder((inscricao, EvidenciaDoRetornoDoInep.ConflitoPendente(2025)));
        ResponderConflitos(Conflito(inscricao, decidido: true, CursoA, CursoB));

        SituacaoDaImportacaoDasNotasDto situacao = await ConsultarAsync(versao);

        situacao.Resumo.Should().BeEquivalentTo(new ResumoDaImportacaoDasNotasDto(
            1, [new(Edicao, 3, 2, ConsultaCompleta: true, ConflitosSemDecisao: 1)], 0, 0, 1));
        situacao.Impedimentos.Select(static causa => causa.Codigo).Should().Equal(CalculoDaClassificacaoErrorCodes.ConflitoDoInepPendente);
    }

    [Fact(DisplayName = "Com a consulta completa, conta quem não teve resultado em nenhuma edição e os conflitos já decididos")]
    public async Task ConsultaCompleta()
    {
        Guid versao = _cenario.Publicar(Coletados);
        Guid semResultado = Inscrever(versao);
        Guid decidida = Inscrever(versao);
        Responder((semResultado, EvidenciaDoRetornoDoInep.SemResultado(2025)), (decidida, EvidenciaDoRetornoDoInep.ComResultado(2025)));
        ResponderConflitos(Conflito(decidida, decidido: true));

        SituacaoDaImportacaoDasNotasDto situacao = await ConsultarAsync(versao);

        situacao.Resumo.Should().BeEquivalentTo(new ResumoDaImportacaoDasNotasDto(
            2, [new(Edicao, 3, 2, ConsultaCompleta: true, ConflitosSemDecisao: 0)], 1, 1, 0));
        situacao.Impedimentos.Should().BeEmpty();
    }

    [Fact(DisplayName = "O que só impede o cálculo é aviso, sem indicar a consulta de pendências, e nada na resposta identifica inscrição")]
    public async Task Avisos()
    {
        Guid versao = _cenario.Publicar(Coletados);
        Guid inscricao = _cenario.Inscrever(versao, OpcoesDeCursoDaInscricao.Reidratar(CursoA, null), null,
            ("DATA_NASCIMENTO", "2001-02-03"), ("EDICOES_DO_ENEM", new[] { Edicao }));
        Responder((inscricao, EvidenciaDoRetornoDoInep.SemResultado(2025)));

        SituacaoDaImportacaoDasNotasDto situacao = await ConsultarAsync(versao);

        situacao.Avisos!.Select(static causa => causa.Codigo).Should().Equal(
            CalculoDaClassificacaoErrorCodes.InscricaoSemModalidade, CalculoDaClassificacaoErrorCodes.NotaDaEtapaAusente);
        situacao.Avisos.Should().AllSatisfy(static causa => causa.Mensagem.Should().NotContain("consulta de pendências"));
        situacao.Impedimentos.Should().BeEmpty();
        JsonSerializer.Serialize(situacao, Web).Should().NotContain(inscricao.ToString()).And.NotContain("00000001");
    }

    [Fact(DisplayName = "Se o edital mudou entre a autorização e a leitura, as duas consultas são recusadas sem ler mais nada")]
    public async Task VersaoMudou()
    {
        Guid autorizada = _cenario.Publicar(Coletados);
        _cenario.Publicar(Coletados);

        Result<SituacaoDaImportacaoDasNotasDto> situacao = await _cenario.ConsultarImportacaoAsync(autorizada, LogoDepois, _verificador);
        Result<AndamentoDoCalculoDaClassificacaoDto> andamento = await _cenario.ConsultarAndamentoAsync(autorizada, LogoDepois, EtapaDoEnem.Id);

        situacao.Error!.Code.Should().Be(AtoDaBancaErrorCodes.ConfiguracaoMudou);
        andamento.Error!.Code.Should().Be(AtoDaBancaErrorCodes.ConfiguracaoMudou);
        await _cenario.Confirmacoes.DidNotReceive().ObterUltimaDaEtapaAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "O andamento é verdadeiro até um instante antes dos cinco minutos, sem reler as inscrições")]
    [InlineData(299, false, true)]
    [InlineData(299, true, true)]
    [InlineData(300, false, false)]
    public async Task Andamento(int segundos, bool haCalculoAntigoDeOutrosDados, bool esperado)
    {
        Guid versao = _cenario.Publicar(Coletados);
        Confirmar(versao);
        if (haCalculoAntigoDeOutrosDados) Calculado(versao, new string('a', 64), ConfirmadaEm.AddDays(-1));

        Result<AndamentoDoCalculoDaClassificacaoDto> andamento =
            await _cenario.ConsultarAndamentoAsync(versao, ConfirmadaEm.AddSeconds(segundos), EtapaDoEnem.Id);

        andamento.Value.Should().Be(new AndamentoDoCalculoDaClassificacaoDto(esperado, ConfirmadaEm.AddSeconds(segundos)));
        await _cenario.Participantes.DidNotReceive().LerAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "Não há andamento sem confirmação, sem o resumo dela ou em outra etapa")]
    [InlineData("sem confirmação")]
    [InlineData("sem resumo")]
    [InlineData("outra etapa")]
    public async Task SemAndamento(string caso)
    {
        Guid versao = _cenario.Publicar(Coletados);
        if (caso != "sem confirmação") Confirmar(versao, caso == "sem resumo" ? null : new string('c', 64));

        Result<AndamentoDoCalculoDaClassificacaoDto> andamento = await _cenario.ConsultarAndamentoAsync(
            versao, LogoDepois, caso == "outra etapa" ? Guid.CreateVersion7() : EtapaDoEnem.Id);

        andamento.Value!.EmAndamento.Should().BeFalse();
    }

    [Theory(DisplayName = "Não há andamento com o cálculo gravado desde a confirmação ou com o anterior dos mesmos dados")]
    [InlineData('a', 0)]
    [InlineData('a', 1)]
    [InlineData('c', -1)]
    public async Task SemAndamento_JaCalculado(char dados, int segundos)
    {
        Guid versao = _cenario.Publicar(Coletados);
        Confirmar(versao);
        Calculado(versao, new string(dados, 64), ConfirmadaEm.AddSeconds(segundos));

        Result<AndamentoDoCalculoDaClassificacaoDto> andamento =
            await _cenario.ConsultarAndamentoAsync(versao, LogoDepois, EtapaDoEnem.Id);

        andamento.Value!.EmAndamento.Should().BeFalse();
    }

    [Fact(DisplayName = "Não há andamento com o resultado já publicado")]
    public async Task SemAndamento_ResultadoPublicado()
    {
        Guid versao = _cenario.Publicar(Coletados);
        Confirmar(versao);
        await _cenario.PublicarItemAsync(Resultado);

        Result<AndamentoDoCalculoDaClassificacaoDto> andamento =
            await _cenario.ConsultarAndamentoAsync(versao, LogoDepois, EtapaDoEnem.Id);

        andamento.Value!.EmAndamento.Should().BeFalse();
    }

    private void Calculado(Guid versao, string resumo, DateTimeOffset calculadoEm) =>
        _cenario.Ultimos.LerAsync(default!, default).ReturnsForAnyArgs(new UltimoCalculoDaClassificacao(Guid.CreateVersion7(), 1, versao,
            SituacaoDoCalculo.Concluido, resumo, new string('b', 64), calculadoEm, VersaoDoCalculoDaClassificacao.Atual));

    private void RegistrarDepoisDaConfirmacao(MotivoDaConfirmacaoSemValor motivo)
    {
        DateTimeOffset depois = ConfirmadaEm.AddSeconds(1);
        _cenario.DadosDaImportacao = motivo switch
        {
            MotivoDaConfirmacaoSemValor.ArquivoRecebidoDepois => _cenario.DadosDaImportacao with { UltimoArquivoRecebidoEm = depois },
            MotivoDaConfirmacaoSemValor.ConflitoDecididoDepois => _cenario.DadosDaImportacao with { UltimoConflitoDecididoEm = depois },
            MotivoDaConfirmacaoSemValor.EnvioGeradoDepois => _cenario.DadosDaImportacao with { UltimoEnvioGeradoEm = depois },
            _ => _cenario.DadosDaImportacao with { FimDasInscricoes = depois },
        };
    }

    private void Conceder(bool importar, bool consultarClassificacao) =>
        _verificador.PodeAsync(default!, default, default).ReturnsForAnyArgs(chamada =>
        {
            PermissionRequirement pedida = chamada.Arg<PermissionRequirement>();
            bool concedida = pedida == PermissaoSelecao.NotasEnemImportar.Requisito ? importar
                : pedida == PermissaoSelecao.ClassificacaoConsultar.Requisito && consultarClassificacao;
            return concedida ? ResultadoDoAcesso.Permitido : ResultadoDoAcesso.Negado;
        });

    private async Task<SituacaoDaImportacaoDasNotasDto> ConsultarAsync(Guid versao, DateTimeOffset? instante = null) =>
        (await _cenario.ConsultarImportacaoAsync(versao, instante ?? LogoDepois, _verificador)).Value!;

    private ConfirmacaoDaImportacaoDasNotas Confirmar(Guid versao) => Confirmar(versao, new string('c', 64));

    private ConfirmacaoDaImportacaoDasNotas Confirmar(Guid versao, string? resumo)
    {
        ConfirmacaoDaImportacaoDasNotas confirmacao = ConfirmacaoDaImportacaoDasNotas.Registrar(_cenario.ProcessoId, EtapaDoEnem.Id,
            new(Guid.CreateVersion7(), versao, Guid.CreateVersion7()), new("conta-de-marlene", "Marlene", ConfirmadaEm), resumo);
        _cenario.Confirmacoes.ObterUltimaDaEtapaAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(confirmacao);
        return confirmacao;
    }

    private Guid Inscrever(Guid versao, Guid? segundaOpcao = null) => _cenario.Inscrever(versao, OpcoesDeCursoDaInscricao.Reidratar(CursoA, segundaOpcao),
        new(["AC"], []), ("DATA_NASCIMENTO", "2001-02-03"), ("EDICOES_DO_ENEM", new[] { Edicao }));

    private void Responder(params (Guid Inscricao, EvidenciaDoRetornoDoInep Evidencia)[] respostas) =>
        _cenario.Retornos.LerAsync(default!, default).ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<EvidenciasDaInscricaoDoInep>>(
            [.. respostas.Select(static resposta => new EvidenciasDaInscricaoDoInep(resposta.Inscricao, [resposta.Evidencia]))]));

    // O cálculo só procura os conflitos das inscrições que o leitor das avaliações aponta.
    private void ResponderConflitos(params ConflitoDoRetornoDoInep[] conflitos)
    {
        _cenario.Conflitos.ListarAsync(default, default, default!, default)
            .ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<ConflitoDoRetornoDoInep>>(conflitos));
        _cenario.Avaliacoes.ListarAsync(default, default!, default).ReturnsForAnyArgs(Task.FromResult(new AvaliacoesDaEtapaLidas(
            [], [.. conflitos.Select(static conflito => new ConflitoDaInscricao(conflito.Inscricao.Id, EdicaoDoEnemDaNota.De(Edicao)))])));
    }

    // A decisão, quando há, é só a do primeiro curso.
    private static ConflitoDoRetornoDoInep Conflito(Guid inscricao, bool decidido, params Guid[] cursos)
    {
        Guid[] atuais = cursos.Length == 0 ? [CursoA] : cursos;
        // Com a mesma nota nas cinco áreas, a média é ela em qualquer peso, e o cálculo a reconhece como a da linha.
        LinhaDoConflito linha = new(Guid.CreateVersion7(), 1, "270000000001",
            [.. AreaDoEnem.Todas.Select(static area => new NotaDoConflito(area, 500m, SituacaoDaProvaNoEnem.Presente))],
            [.. atuais.Select(static curso => new AvaliacaoDaLinhaDoConflito(curso, "SAUDE_E_BIOLOGICAS", 500m, 1m))]);
        DecisaoVigenteDoConflito[] decisoes = decidido
            ? [new(Guid.CreateVersion7(), atuais[0], linha.Id, 1, null, Envio.AddDays(32), TextoSensivelCifrado.Reidratar([1]))]
            : [];
        return new(Guid.CreateVersion7(), Guid.CreateVersion7(), new(inscricao, "00000002", Guid.CreateVersion7(), atuais[0], null),
            Vigente: true, atuais, [linha], decisoes);
    }
}
