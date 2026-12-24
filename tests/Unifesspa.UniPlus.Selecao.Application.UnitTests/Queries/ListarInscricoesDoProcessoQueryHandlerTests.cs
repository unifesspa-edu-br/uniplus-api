namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.InscricoesDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.ListagemDeInscricoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.ListagemDeInscricoesDeTeste;

public sealed class ListarInscricoesDoProcessoQueryHandlerTests
{
    private readonly ListagemDeInscricoesDeTeste _cenario = new();

    [Fact(DisplayName = "Diogo com dados pessoais lista 20 inscrições com nome, sem CPF, e grava 20 registros com a decisão de dados pessoais")]
    public async Task ComDadosPessoais_ListaEGravaUmRegistroPorInscricao()
    {
        DecisoesDeAcessoDeTeste diogo = new("diogo.souza", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosPessoaisConsultar);
        ResumoDaInscricaoDoProcesso[] vinte = [.. Enumerable.Range(1, 20).Select(Resumo)];
        _cenario.Paginar(vinte);

        ListarInscricoesDoProcessoResult resultado = await _cenario.Listar(diogo);

        InscricaoDoProcessoDto primeira = resultado.Items[0];
        primeira.Nome!.Valor.Should().Be(PersonasDeTeste.NomeFernandaDrumond);
        primeira.Cpf.Should().BeNull("o CPF mascarado sai pela permissão do identificador, e não pela de dados pessoais");
        primeira.NumeroInscricao.Should().BeNull("o número é dado interno e Diogo não tem essa permissão");
        await diogo.RegistrouCadaInscricaoComAsync(CodigoPessoais, [.. vinte.Select(static i => i.Id)]);
    }

    [Fact(DisplayName = "Decisão negada recusa a listagem sem ler as inscrições e registra a negativa")]
    public async Task DecisaoNegada_RecusaSemLerERegistra()
    {
        DecisoesDeAcessoDeTeste kevin = new("kevin.carvalho");

        Result<ListarInscricoesDoProcessoResult> resultado = await _cenario.Responder(kevin);

        resultado.Error!.Code.Should().Be(AcessoAoProcesso.NaoEncontrado().Code);
        _cenario.Inscricoes.ReceivedCalls().Should().BeEmpty();
        await kevin.Verificador.Received(1).RegistrarDesfechoAsync(
            Arg.Is<IReadOnlyCollection<DecisaoDeAcesso>>(d => d.Single() is DecisaoNegada), IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Com dados internos e sem dados públicos a linha traz id, número e data")]
    public async Task ComDadosInternos_TrazIdNumeroEData()
    {
        DecisoesDeAcessoDeTeste erick = new("erick.araujo", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosInternosConsultar);
        _cenario.Paginar([Resumo(1)]);

        InscricaoDoProcessoDto linha = (await _cenario.Listar(erick)).Items.Single();

        linha.Id.Should().NotBeEmpty();
        linha.NumeroInscricao.Should().Be("000001");
        linha.EnviadaEm.Should().NotBeNull();
        (linha.Situacao, linha.Ofertas).Should().Be((null, null));
    }

    [Fact(DisplayName = "Isabella com o identificador mascarado lista o CPF mascarado sem revelação, e o registro de cada linha leva o identificador")]
    public async Task ComIdentificador_ListaOCpfMascarado()
    {
        DecisoesDeAcessoDeTeste isabella = new("isabella.nunes", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosIdentificadoresConsultar);
        _cenario.Paginar([Resumo(1)]);

        ListarInscricoesDoProcessoResult resultado = await _cenario.Listar(isabella);

        resultado.Items.Single().Cpf.Should().Be(new CpfMascaradoDto(PersonasDeTeste.FernandaDrumond.Mascarado, PodeRevelar: false));
        await _cenario.Inscricoes.Received(1).ListarEnviadasDoProcessoAsync(
            ProcessoId, null, null, 100, PaginationDirection.Next, Arg.Is<DadosPessoaisLidosNaListagem>(d => !d.Nome && d.Cpf && d.VersoesDoNome != null && !d.VersoesDoNome.Any()), Arg.Any<CancellationToken>());
        await isabella.Verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Is<DecisaoPermitida>(d => d.Registro.Permissao == CodigoIdentificadores),
            ResourceTiposSelecao.Inscricao, Arg.Any<IReadOnlyCollection<Guid>>(), true, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Com o identificador e os dados sensíveis permitidos e o nome sensível, o registro de cada linha leva a classe sensível")]
    public async Task ComIdentificadorESensivel_RegistraASensivel()
    {
        (IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = ProcessoComDadosDoNome(("NOME", "SENSIVEL"));
        DecisoesDeAcessoDeTeste persona = new(
            "diogo.souza", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosIdentificadoresConsultar, PermissaoSelecao.DadosSensiveisConsultar);
        _cenario.Paginar([Resumo(1)]);

        await _cenario.Listar(persona, processos, codecs);

        await persona.Verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Is<DecisaoPermitida>(d => d.Registro.Permissao == CodigoSensiveis),
            ResourceTiposSelecao.Inscricao, Arg.Any<IReadOnlyCollection<Guid>>(), true, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Com o identificador permitido e o nome sensível sem permissão, o registro de cada linha leva o identificador")]
    public async Task ComIdentificadorSemSensivel_RegistraOIdentificador()
    {
        (IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = ProcessoComDadosDoNome(("NOME", "SENSIVEL"));
        DecisoesDeAcessoDeTeste persona = new("diogo.souza", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosIdentificadoresConsultar);
        _cenario.Paginar([Resumo(1)]);

        await _cenario.Listar(persona, processos, codecs);

        await persona.Verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Is<DecisaoPermitida>(d => d.Registro.Permissao == CodigoIdentificadores),
            ResourceTiposSelecao.Inscricao, Arg.Any<IReadOnlyCollection<Guid>>(), true, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Avaliação cega: com dados públicos e sem dados pessoais a linha traz curso e situação, sem nome nem CPF")]
    public async Task SemDadosPessoais_NaoTrazNomeNemCpf()
    {
        DecisoesDeAcessoDeTeste leandro = new("leandro.viana", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosPublicosConsultar);
        _cenario.Paginar([Resumo(1)]);

        ListarInscricoesDoProcessoResult resultado = await _cenario.Listar(leandro);

        InscricaoDoProcessoDto linha = resultado.Items.Single();
        linha.Situacao.Should().Be(CodigoComRotulo<SituacaoInscricao>.De(SituacaoInscricao.Enviada));
        linha.Ofertas.Should().Equal(new OfertaEscolhidaDto(Curso, null, 1));
        (linha.Nome, linha.Cpf, linha.NumeroInscricao, linha.EnviadaEm).Should().Be((null, null, null, null));
    }

    [Fact(DisplayName = "Só com a permissão de acesso a linha traz apenas o id, e o registro vai pela decisão do acesso ao resource")]
    public async Task SoComAcessoAoResource_LinhaVaziaERegistroDoAcesso()
    {
        DecisoesDeAcessoDeTeste kevin = new("kevin.carvalho", PermissaoSelecao.InscricoesConsultar);
        _cenario.Paginar([Resumo(1)]);

        ListarInscricoesDoProcessoResult resultado = await _cenario.Listar(kevin);

        InscricaoDoProcessoDto linha = resultado.Items.Single();
        linha.Id.Should().NotBeEmpty();
        linha.Processo.Nome.Should().Be("PSR 2027");
        (linha.Situacao, linha.Ofertas, linha.Nome, linha.Cpf, linha.NumeroInscricao).Should().Be((null, null, null, null, null));
        await kevin.Verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Is<DecisaoPermitida>(d => d.Registro.Permissao == CodigoAcesso),
            ResourceTiposSelecao.Inscricao, Arg.Any<IReadOnlyCollection<Guid>>(), true, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Falha ao registrar recusa a consulta: a página não sai")]
    public async Task FalhaAoRegistrar_RecusaAConsulta()
    {
        DecisoesDeAcessoDeTeste diogo = new("diogo.souza", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosPessoaisConsultar);
        _cenario.Paginar([Resumo(1)]);
        diogo.Verificador
            .RegistrarParaCadaAsync(default!, default!, default!, default, default)
            .ReturnsForAnyArgs(Task.FromException(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("broker"))));

        Func<Task> listar = () => _cenario.Listar(diogo);

        await listar.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
    }

    [Fact(DisplayName = "Só com dados públicos o registro de cada linha leva dados-publicos, e não o acesso ao resource")]
    public async Task SoComDadosPublicos_RegistraDadosPublicos()
    {
        DecisoesDeAcessoDeTeste leandro = new("leandro.viana", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosPublicosConsultar);
        _cenario.Paginar([Resumo(1)]);

        await _cenario.Listar(leandro);

        await leandro.Verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Is<DecisaoPermitida>(d => d.Registro.Permissao == CodigoPublicos),
            ResourceTiposSelecao.Inscricao, Arg.Any<IReadOnlyCollection<Guid>>(), true, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Sem dados pessoais a página é buscada sem ler nome nem CPF")]
    public async Task SemDadosPessoais_NaoLeNomeNemCpf()
    {
        DecisoesDeAcessoDeTeste leandro = new("leandro.viana", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosPublicosConsultar);
        _cenario.Paginar([Resumo(1)]);

        await _cenario.Listar(leandro);

        await _cenario.Inscricoes.Received(1).ListarEnviadasDoProcessoAsync(
            ProcessoId, null, null, 100, PaginationDirection.Next, Arg.Is<DadosPessoaisLidosNaListagem>(d => !d.Nome && !d.Cpf && d.VersoesDoNome != null && !d.VersoesDoNome.Any()), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Página com inscrições de duas versões: cada linha nomeia as ofertas pela sua versão, com uma leitura de versões e nenhuma por inscrição")]
    public async Task DuasVersoes_CadaLinhaUsaOsNomesDaSuaVersao()
    {
        (IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs) = _cenario.DuasVersoesComOfertas();
        DecisoesDeAcessoDeTeste persona = new("diogo.souza", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosPublicosConsultar);

        IReadOnlyList<InscricaoDoProcessoDto> linhas = (await _cenario.Listar(persona, processos, codecs)).Items;

        linhas[0].Ofertas!.Select(static o => (o.Nome is not null, o.Ordem)).Should().Equal((true, 1), (false, 2));
        linhas[1].Ofertas!.Select(static o => (o.Nome is not null, o.Ordem)).Should().Equal((true, 1));
        await processos.Received(1).ObterVersoesAsync(ProcessoId, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Sem dados públicos as ofertas da linha são omitidas e o processo sai")]
    public async Task SemDadosPublicos_OmiteAsOfertas()
    {
        DecisoesDeAcessoDeTeste erick = new("erick.araujo", PermissaoSelecao.InscricoesConsultar, PermissaoSelecao.DadosInternosConsultar);
        _cenario.Paginar([Resumo(1)]);

        InscricaoDoProcessoDto linha = (await _cenario.Listar(erick)).Items.Single();

        linha.Ofertas.Should().BeNull();
        linha.Processo.Should().Be(new ProcessoDaInscricaoDto(ProcessoId, "PSR 2027"));
    }

}
