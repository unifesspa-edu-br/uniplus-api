namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.ManifestacoesDeInteresse;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.Extensions;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDaListaDasManifestacoes;

public sealed class ListarManifestacoesDaChamadaQueryHandlerTests
{
    [Fact(DisplayName = "Com os dados internos e públicos na unidade da fase, a linha traz o número, o curso e a data e hora")]
    public async Task Listar_ComAsDuasClasses_TrazTudo()
    {
        CenarioDaListaDasManifestacoes cenario = new();
        ManifestacaoDeInteresseRecebida primeira = cenario.Confirmada("000001");
        ManifestacaoDeInteresseRecebida segunda = cenario.Confirmada("000002");

        ManifestacoesDaChamada pagina = (await cenario.ListarAsync(Pessoa(
            PermissaoSelecao.ManifestacoesDeInteresseConsultar, PermissaoSelecao.DadosInternosConsultar, PermissaoSelecao.DadosPublicosConsultar))).Value!;

        CursoDaManifestacaoDto curso = new(cenario.Oferta.OfertaCursoOrigemId, cenario.Oferta.Nome);
        pagina.Itens.Should().Equal(
            new ManifestacaoDaChamadaDto(primeira.Id, "000001", curso, primeira.ConfirmadaEm),
            new ManifestacaoDaChamadaDto(segunda.Id, "000002", curso, segunda.ConfirmadaEm));
        pagina.Anterior.Should().BeNull();
        pagina.Proximo.Should().Be(Seguinte);
    }

    [Fact(DisplayName = "Mesmo com todas as classes de dado, a resposta não tem o nome nem o CPF")]
    public async Task Listar_ComTodasAsClasses_NaoTrazNomeNemCpf()
    {
        CenarioDaListaDasManifestacoes cenario = new();
        cenario.Confirmada("000001");

        ManifestacoesDaChamada pagina = (await cenario.ListarAsync(Pessoa(
            PermissaoSelecao.ManifestacoesDeInteresseConsultar, PermissaoSelecao.DadosInternosConsultar, PermissaoSelecao.DadosPublicosConsultar,
            PermissaoSelecao.DadosPessoaisConsultar, PermissaoSelecao.DadosIdentificadoresConsultar))).Value!;

        using JsonDocument linha = JsonSerializer.SerializeToDocument(pagina.Itens.Single());
        linha.RootElement.EnumerateObject().Select(static campo => campo.Name)
            .Should().BeEquivalentTo("Id", "NumeroInscricao", "Curso", "ConfirmadaEm");
    }

    [Fact(DisplayName = "Só com os dados públicos, a linha traz o curso, sem o número nem a data e hora")]
    public async Task Listar_SoDadosPublicos_OmiteOsInternos()
    {
        CenarioDaListaDasManifestacoes cenario = new();
        cenario.Confirmada("000001");

        ManifestacaoDaChamadaDto linha = await UnicaLinhaAsync(cenario, PermissaoSelecao.DadosPublicosConsultar);

        linha.Curso.Should().NotBeNull();
        linha.NumeroInscricao.Should().BeNull();
        linha.ConfirmadaEm.Should().BeNull();
    }

    [Fact(DisplayName = "Só com os dados internos, a linha traz o número e a data e hora, sem o curso")]
    public async Task Listar_SoDadosInternos_OmiteOCurso()
    {
        CenarioDaListaDasManifestacoes cenario = new();
        cenario.Confirmada("000001");

        ManifestacaoDaChamadaDto linha = await UnicaLinhaAsync(cenario, PermissaoSelecao.DadosInternosConsultar);

        linha.Curso.Should().BeNull();
        linha.NumeroInscricao.Should().Be("000001");
        linha.ConfirmadaEm.Should().NotBeNull();
    }

    [Fact(DisplayName = "A permissão de dados em outra unidade não abre os campos")]
    public async Task Listar_DadosEmOutraUnidade_OmiteTudo()
    {
        CenarioDaListaDasManifestacoes cenario = new();
        ManifestacaoDeInteresseRecebida confirmacao = cenario.Confirmada("000001");
        DecisoesDeAcessoDeTeste pessoa = Pessoa(PermissaoSelecao.ManifestacoesDeInteresseConsultar,
                PermissaoSelecao.DadosInternosConsultar, PermissaoSelecao.DadosPublicosConsultar)
            .NaUnidade(PermissaoSelecao.DadosInternosConsultar, Guid.CreateVersion7())
            .NaUnidade(PermissaoSelecao.DadosPublicosConsultar, Guid.CreateVersion7());

        (await cenario.ListarAsync(pessoa)).Value!.Itens.Should().Equal(new ManifestacaoDaChamadaDto(confirmacao.Id, null, null, null));
    }

    [Fact(DisplayName = "Com duas opções, a linha traz o curso indicado e, sem indicação, nenhum")]
    public async Task Listar_DuasOpcoes_SoOIndicado()
    {
        CenarioDaListaDasManifestacoes cenario = new();
        Guid outra = Guid.CreateVersion7();
        cenario.Confirmada("000001", segundaOpcao: outra);
        cenario.Confirmada("000002", segundaOpcao: outra, listaDeEspera: outra);

        ManifestacoesDaChamada pagina = (await cenario.ListarAsync(Pessoa(
            PermissaoSelecao.ManifestacoesDeInteresseConsultar, PermissaoSelecao.DadosPublicosConsultar))).Value!;

        pagina.Itens.Select(static linha => linha.Curso?.OfertaCursoId).Should().Equal(null, outra);
    }

    [Theory(DisplayName = "Cada inscrição exibida é registrada uma vez, com a classe mais alta que a pessoa exerceu")]
    [InlineData(true, true, PermissaoSelecao.DadosInternosConsultar)]
    [InlineData(false, true, PermissaoSelecao.DadosPublicosConsultar)]
    [InlineData(false, false, PermissaoSelecao.ManifestacoesDeInteresseConsultar)]
    public async Task Listar_RegistraCadaInscricao(bool internos, bool publicos, PermissaoSelecao registrada)
    {
        CenarioDaListaDasManifestacoes cenario = new();
        Guid[] inscricoes = [cenario.Confirmada("000001").InscricaoId, cenario.Confirmada("000002").InscricaoId];
        List<PermissaoSelecao> permissoes = [PermissaoSelecao.ManifestacoesDeInteresseConsultar];
        if (internos) permissoes.Add(PermissaoSelecao.DadosInternosConsultar);
        if (publicos) permissoes.Add(PermissaoSelecao.DadosPublicosConsultar);
        DecisoesDeAcessoDeTeste pessoa = Pessoa([.. permissoes]);

        await cenario.ListarAsync(pessoa);

        string codigo = registrada.Codigo;
        await pessoa.Verificador.Received(1).RegistrarParaCadaAsync(
            Arg.Is<DecisaoPermitida>(d => d.Registro.Permissao == codigo), ResourceTiposSelecao.Inscricao,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(inscricoes)), true, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A outra fase em chamadas recebe a lista vazia, sem ler as confirmações nem registrar acesso")]
    public async Task Listar_ChamadaDeOutraFase_VemVazia()
    {
        CenarioDaListaDasManifestacoes cenario = new();
        cenario.Confirmada("000001");
        // A pessoa tem as permissões na unidade da outra fase, e não na da fase do prazo.
        DecisoesDeAcessoDeTeste pessoa = Pessoa(PermissaoSelecao.ManifestacoesDeInteresseConsultar, PermissaoSelecao.DadosInternosConsultar)
            .NaUnidade(PermissaoSelecao.ManifestacoesDeInteresseConsultar, UnidadesDeTeste.Cga.OrigemId)
            .NaUnidade(PermissaoSelecao.DadosInternosConsultar, UnidadesDeTeste.Cga.OrigemId);

        Result<ManifestacoesDaChamada> resultado = await cenario.ListarAsync(pessoa, faseId: cenario.OutraFaseComChamadas);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().BeEquivalentTo(new ManifestacoesDaChamada([], null, null));
        cenario.Confirmacoes.ReceivedCalls().Should().BeEmpty();
        await pessoa.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }

    [Fact(DisplayName = "Se o acesso não puder ser registrado, a página não sai")]
    public async Task Listar_FalhaAoRegistrar_NaoDevolveAPagina()
    {
        CenarioDaListaDasManifestacoes cenario = new();
        cenario.Confirmada("000001");
        DecisoesDeAcessoDeTeste pessoa = Pessoa(PermissaoSelecao.ManifestacoesDeInteresseConsultar, PermissaoSelecao.DadosInternosConsultar);
        pessoa.Verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default)
            .ReturnsForAnyArgs(Task.FromException(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("sem registro"))));

        await FluentActions.Awaiting(() => cenario.ListarAsync(pessoa)).Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
    }

    [Fact(DisplayName = "Se a permissão deixa de valer antes do registro, a página não sai e a negativa fica registrada")]
    public async Task Listar_PermissaoRetiradaAntesDoRegistro_RecusaERegistraANegativa()
    {
        CenarioDaListaDasManifestacoes cenario = new();
        cenario.Confirmada("000001");
        DecisoesDeAcessoDeTeste pessoa = Pessoa(PermissaoSelecao.ManifestacoesDeInteresseConsultar);
        RetirarSobreAsInscricoes(pessoa);

        (await cenario.ListarAsync(pessoa)).Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");

        await pessoa.Verificador.Received(1).RegistrarDesfechoAsync(
            Arg.Is<IReadOnlyCollection<DecisaoDeAcesso>>(decisoes => decisoes.Single() is DecisaoNegada),
            IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
        await pessoa.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
        cenario.Confirmacoes.ReceivedCalls().Should().NotBeEmpty("a perda da permissão é a de depois da leitura, antes do registro");
    }

    // A conferência da chamada decide sobre a fase; a permissão deixa de valer só na decisão sobre as inscrições.
    private static void RetirarSobreAsInscricoes(DecisoesDeAcessoDeTeste pessoa)
    {
        DecisoesDeAcessoDeTeste semPermissao = new("betina.neves");
        pessoa.Verificador.Configure().AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada => Task.FromResult(
            (chamada.ArgAt<ResourceContext?>(1)!.ResourceTipo == ResourceTiposSelecao.Inscricao ? semPermissao : pessoa)
                .Decidir(chamada.ArgAt<PermissionRequirement>(0), chamada.ArgAt<ResourceContext?>(1)!)));
    }

    [Fact(DisplayName = "Quem só define o prazo não recebe a lista de quem confirmou, e nenhuma confirmação é lida")]
    public async Task Listar_SoDefinePrazo_NaoLista()
    {
        CenarioDaListaDasManifestacoes cenario = new();
        cenario.Confirmada("000001");

        (await cenario.ListarAsync(Pessoa(PermissaoSelecao.ManifestacoesDeInteresseDefinirPrazo))).Error!.Code
            .Should().Be("ProcessoSeletivo.NaoEncontrado");

        cenario.Confirmacoes.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "A fase sem chamadas e o número inválido são recusados juntos, sem ler as confirmações")]
    public async Task Listar_FaseSemChamadasENumeroInvalido_RecusaSemLer()
    {
        CenarioDaListaDasManifestacoes cenario = new();

        Result<ManifestacoesDaChamada> resultado = await cenario.ListarAsync(
            Pessoa(PermissaoSelecao.ManifestacoesDeInteresseConsultar), 0, cenario.FaseSemChamadas);

        resultado.Errors.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            (null, ManifestacaoDeInteresseErrorCodes.FaseSemChamadas),
            ("numero", CadastroDeReservaErrorCodes.NumeroDaChamadaInvalido));
        cenario.Confirmacoes.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "Se a retificação passou a fase a outra unidade depois da entrada do pedido, a unidade anterior não lê")]
    public async Task Listar_UnidadeTrocadaDepoisDaEntrada_RecusaSemLer()
    {
        CenarioDaListaDasManifestacoes cenario = new();
        cenario.Confirmada("000001");
        DecisoesDeAcessoDeTeste daUnidadeAnterior = Pessoa(PermissaoSelecao.ManifestacoesDeInteresseConsultar, PermissaoSelecao.DadosInternosConsultar)
            .NaUnidade(PermissaoSelecao.ManifestacoesDeInteresseConsultar, Guid.CreateVersion7());

        (await cenario.ListarAsync(daUnidadeAnterior)).Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");

        cenario.Confirmacoes.ReceivedCalls().Should().BeEmpty();
    }

    private static async Task<ManifestacaoDaChamadaDto> UnicaLinhaAsync(CenarioDaListaDasManifestacoes cenario, PermissaoSelecao dados) =>
        (await cenario.ListarAsync(Pessoa(PermissaoSelecao.ManifestacoesDeInteresseConsultar, dados))).Value!.Itens.Single();
}
