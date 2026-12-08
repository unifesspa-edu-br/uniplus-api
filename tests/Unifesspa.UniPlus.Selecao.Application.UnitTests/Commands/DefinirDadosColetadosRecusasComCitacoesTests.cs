namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;

public sealed class DefinirDadosColetadosRecusasComCitacoesTests
{
    private static readonly (string? Field, string Code) TipoDeCampoInvalido =
        ("itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoInvalido);
    private static readonly (string? Field, string Code) OrdemDoGrupoAusente =
        ("grupos[0].ordem", CodigosDeValidacao.Obrigatorio);

    private static IEnumerable<(string? Field, string Code)> Recusas(Result resultado) =>
        resultado.Errors.Select(static e => (e.Field, e.Error.Code));

    private static DadoColetadoInput ItemDeTipoInvalido(string dado) => EntradaDoDadoColetadoDeTeste.Coletando(dado)
        .ComRotulo("Campo").DoTipo("INVALIDO").Construir();

    private static DadoColetadoInput ItemCitandoDadoDesconhecido() => ItemComCitacao("FAIXA_DE_RENDA", "DE_18_A_59");

    private static GrupoColetadoInput GrupoSemOrdem() => Composicao() with { Ordem = null };

    private static DadoColetadoInput ItemComCitacao(string dado, object valor) => EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", 1)
        .ComRotulo("Baixa renda").ComObrigatoriedade("NUNCA").ExibidoQuando([[Condicao(dado, "IGUAL", valor)]]).Construir();

    private static GrupoColetadoInput ComposicaoSemExibicao() =>
        Composicao() with { Regras = Composicao().Regras! with { Exibicao = null } };

    private static DefinirDadosColetadosCommand Comando(ProcessoSeletivo processo, IReadOnlyList<DadoColetadoInput>? itens,
        IReadOnlyList<GrupoColetadoInput>? grupos = null) => new(processo.Id, PapelDoFormularioDeTeste.Habilitacao.Codigo(), itens, grupos);

    [Fact]
    public async Task Handle_ItemEGrupoValidosComMesmaOrdem_RecusaOrdem()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput item = EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", 1).ComRotulo("Renda").Construir();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), Comando(processo, [item], [ComposicaoSemExibicao()]));
        Recusas(resultado).Should().Contain((null, GrafoFormularioErrorCodes.OrdemDuplicada));
    }

    [Fact]
    public async Task Handle_TipoInvalidoECitacaoDesconhecida_AcumulaSemAlterarProcesso()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Mocks mocks = NovosMocks(processo, processo.Id);
        Result resultado = await HandleAsync(mocks, Comando(processo, [ItemDeTipoInvalido("COR_RACA"), ItemCitandoDadoDesconhecido()]));
        Recusas(resultado).Should().Equal(
            TipoDeCampoInvalido,
            ("itens[1].regras.exibicao[0][0].dado", GrafoFormularioErrorCodes.CitaDadoNaoConhecido));
        processo.DadosColetados.Should().BeEmpty();
        await mocks.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CitacaoAoItemRecusado_NaoRecusaCitacao()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), Comando(processo, [ItemDeTipoInvalido("COR_RACA"), ItemComCitacao("COR_RACA", "PRETA")]));
        Recusas(resultado).Should().Equal(
            TipoDeCampoInvalido);
    }

    [Fact]
    public async Task Handle_GrupoComCodigoNuloECitacaoDesconhecida_DevolveRecusas()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        GrupoColetadoInput grupo = Composicao() with { Codigo = null!, Ordem = 2 };
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), Comando(processo, [ItemCitandoDadoDesconhecido()], [grupo]));
        Recusas(resultado).Should().Equal(
            ("grupos[0].codigo", GrupoFormularioErrorCodes.CodigoInvalido),
            ("itens[0].regras.exibicao[0][0].dado", GrafoFormularioErrorCodes.CitaDadoNaoConhecido));
    }

    [Fact]
    public async Task Handle_ItemNaoColetavelECitacaoDesconhecida_AcumulaRecusas()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput naoColetavel = EntradaDoDadoColetadoDeTeste.Coletando("RENDA_PER_CAPITA").ComRotulo("Renda").Construir();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), Comando(processo, [naoColetavel, ItemCitandoDadoDesconhecido()]));
        Recusas(resultado).Should().Equal(
            ("itens[0].dadoCodigo", ItemFormularioErrorCodes.DadoNaoColetavel),
            ("itens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoIncoerenteComDominio),
            ("itens[1].regras.exibicao[0][0].dado", GrafoFormularioErrorCodes.CitaDadoNaoConhecido));
    }

    [Fact]
    public async Task Handle_ItemRecusadoAntesDeCitacaoADadoPosterior_PreservaPosicao()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput posterior = EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA", 2).ComRotulo("Cor").DoTipo("ESCOLHA_UNICA").Construir();
        DadoColetadoInput invalido = ItemDeTipoInvalido("NOME_SOCIAL");
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), Comando(processo, [invalido, ItemComCitacao("COR_RACA", "PRETA"), posterior]));
        Recusas(resultado).Should().Equal(
            TipoDeCampoInvalido,
            ("itens[1].regras.exibicao[0][0].dado", GrafoFormularioErrorCodes.CitaDadoPosterior));
    }

    [Fact]
    public async Task Handle_ListaDeItensAusente_DevolveSomenteRecusaDaLista()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), Comando(processo, null));
        Recusas(resultado).Should().Equal(("itens", CodigosDeValidacao.Obrigatorio));
    }

    [Fact]
    public async Task Handle_GrupoRecusadoECitacaoDesconhecida_AcumulaRecusas()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        GrupoColetadoInput grupo = GrupoSemOrdem();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), Comando(processo, [ItemCitandoDadoDesconhecido()], [grupo]));
        Recusas(resultado).Should().Equal(
            OrdemDoGrupoAusente,
            ("itens[0].regras.exibicao[0][0].dado", GrafoFormularioErrorCodes.CitaDadoNaoConhecido));
    }

    [Fact]
    public async Task Handle_DataDeNascimentoRecusada_CitacaoDaFaixaEtariaNaoEJulgada()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput data = ItemDeTipoInvalido("DATA_NASCIMENTO");
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), Comando(processo, [data, ItemComCitacao("FAIXA_ETARIA", 18)]));
        Recusas(resultado).Should().Equal(
            TipoDeCampoInvalido);
    }

    [Fact]
    public async Task Handle_CodigoRepetidoComCopiaRecusada_NaoApontaCitacaoEmPosicaoErrada()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput aceito = EntradaDoDadoColetadoDeTeste.Coletando("COR_RACA", 2).ComRotulo("Cor").DoTipo("ESCOLHA_UNICA").Construir();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), Comando(processo, [ItemDeTipoInvalido("COR_RACA"), ItemComCitacao("COR_RACA", "PRETA"), aceito]));
        Recusas(resultado).Should().Equal(
            TipoDeCampoInvalido, (null, GrafoFormularioErrorCodes.DadoDuplicado),
            ("itens[1].regras.exibicao[0][0].dado", GrafoFormularioErrorCodes.CitaDadoPosterior));
    }

    [Fact]
    public async Task Handle_ItemRecusadoECodigoRepetidoEntreAceitos_AcumulaRecusas()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput aceito = EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", 1).ComRotulo("Renda").Construir();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), Comando(processo, [ItemDeTipoInvalido("COR_RACA"), aceito, aceito with { Ordem = 2 }]));
        Recusas(resultado).Should().Equal(
            TipoDeCampoInvalido, (null, GrafoFormularioErrorCodes.DadoDuplicado));
    }

    [Fact]
    public async Task Handle_ParteRecusadaEOrdemRepetida_AcumulaOrdem()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput invalido = ItemDeTipoInvalido("COR_RACA");
        DadoColetadoInput outro = EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", 0).ComRotulo("Renda").Construir();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), Comando(processo, [invalido, outro]));
        Recusas(resultado).Should().Equal(TipoDeCampoInvalido, (null, GrafoFormularioErrorCodes.OrdemDuplicada));
    }

    [Fact]
    public async Task Handle_ItemSemOrdemAntesDeSecaoInexistente_PreservaPosicaoSemRepeticaoFalsa()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput semOrdem = ItemDeTipoInvalido("COR_RACA") with { Ordem = null };
        DadoColetadoInput outro = EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA", 0).ComRotulo("Renda").Construir() with { PaginaCodigo = "INEXISTENTE" };
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), Comando(processo, [semOrdem, outro]));
        Recusas(resultado).Should().Contain(("itens[1].paginaCodigo", EstruturaFormularioErrorCodes.ItemForaDeSecao));
        Recusas(resultado).Should().NotContain((null, GrafoFormularioErrorCodes.OrdemDuplicada));
    }

    private static TermoExigidoFormulario TermoQueCita(string dado) => TermoExigidoFormulario.Criar(
        "TERMO", 0, new VersaoTermoEscolhida(Guid.CreateVersion7(), Guid.CreateVersion7(), "TERMO_DE_TESTE", 1,
            new ConteudoDaVersaoDoTermo("Declaração", "Texto", "Base legal", new string('a', 64))),
        PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!,
        Obrigatoriedade.Sempre).Value!;

    private static async Task<ProcessoSeletivo> ProcessoComTermoAsync()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        DadoColetadoInput item = EntradaDoDadoColetadoDeTeste.Coletando("BAIXA_RENDA").ComRotulo("Renda").Construir();
        (await DefinirNaHabilitacaoAsync(processo, [item])).IsSuccess.Should().BeTrue();
        processo.DefinirTermosDoFormulario(PapelDoFormularioDeTeste.Habilitacao, [TermoQueCita("BAIXA_RENDA")]).IsSuccess.Should().BeTrue();
        return processo;
    }

    [Fact]
    public async Task Handle_RemocaoDeDadoCitadoPorTermoEErroDePreenchimento_AcumulaRecusas()
    {
        ProcessoSeletivo processo = await ProcessoComTermoAsync();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), Comando(processo, [ItemDeTipoInvalido("COR_RACA")]));
        Recusas(resultado).Should().Equal(
            TipoDeCampoInvalido,
            (null, GrafoFormularioErrorCodes.CitaDadoNaoConhecido));
    }

    [Fact]
    public async Task Handle_ItemRecusadoCitadoPorTermo_NaoRecusaCitacao()
    {
        ProcessoSeletivo processo = await ProcessoComTermoAsync();
        DadoColetadoInput item = ItemDeTipoInvalido("BAIXA_RENDA");
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), Comando(processo, [item]));
        Recusas(resultado).Should().Equal(
            TipoDeCampoInvalido);
    }

    [Fact]
    public async Task Handle_GrupoOmitidoCitaItemRecusado_NaoRecusaCitacao()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        (await HandleAsync(NovosMocks(processo, processo.Id), ComGrupo(processo, Composicao()))).IsSuccess.Should().BeTrue();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), Comando(processo, [ItemDeTipoInvalido("COR_RACA")]));
        Recusas(resultado).Should().Equal(
            TipoDeCampoInvalido);
    }

    private static void PrepararCatalogoDoMembro(Mocks mocks)
    {
        DadoCandidatoView nascimento = VocabularioSeed().Single(static d => d.Codigo == "DATA_NASCIMENTO");
        DadoCandidatoView parentesco = VocabularioSeed().Single(static d => d.Codigo == "PARENTESCO_MEMBRO_FAMILIA");
        DadoCandidatoView renda = VocabularioSeed().Single(static d => d.Codigo == "BAIXA_RENDA");
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com(
            [.. VocabularioSeed(), nascimento with { Codigo = "DATA_NASCIMENTO_MEMBRO_FAMILIA", Escopo = parentesco.Escopo },
                renda with { Codigo = "MAIOR_IDADE_MEMBRO_FAMILIA" }]));
    }

    [Fact]
    public async Task Handle_GrupoRecusadoComNascimentoDoMembro_NaoRecusaCitacaoDaMaioridade()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Mocks mocks = NovosMocks(processo, processo.Id);
        PrepararCatalogoDoMembro(mocks);
        GrupoColetadoInput grupo = GrupoSemOrdem() with
        {
            Subitens = [EntradaDoDadoColetadoDeTeste
                .Coletando("DATA_NASCIMENTO_MEMBRO_FAMILIA").ComRotulo("Data").DoTipo("DATA").Construir()]
        };
        Result resultado = await HandleAsync(mocks, Comando(processo, [ItemComCitacao("MAIOR_IDADE_MEMBRO_FAMILIA", true)], [grupo]));
        Recusas(resultado).Should().Equal(OrdemDoGrupoAusente);
    }

    [Fact]
    public async Task Handle_GrupoRecusadoComCampoCitado_NaoRecusaCitacao()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        GrupoColetadoInput grupo = GrupoSemOrdem();
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), Comando(processo,
            [ItemComCitacao("PARENTESCO_MEMBRO_FAMILIA", "FILHO")], [grupo]));
        Recusas(resultado).Should().Equal(OrdemDoGrupoAusente);
    }

    [Fact]
    public async Task Handle_CodigoDoGrupoAceitoIgualAoItemRecusado_NaoRecusaCitacaoDoCampo()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        GrupoColetadoInput grupo = ComposicaoSemExibicao() with { Codigo = "COR_RACA", Ordem = 2 };
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), Comando(processo,
            [ItemDeTipoInvalido("COR_RACA"), ItemComCitacao("PARENTESCO_MEMBRO_FAMILIA", "FILHO")], [grupo]));
        Recusas(resultado).Should().Equal(TipoDeCampoInvalido, (null, GrafoFormularioErrorCodes.DadoDuplicado),
            ("itens[1].regras.exibicao[0][0].dado", GrafoFormularioErrorCodes.CitaDadoDeMembroForaDoGrupo));
    }

    [Fact]
    public async Task Handle_CodigoDoGrupoAceitoIgualAoCampoDoGrupoRecusado_NaoRecusaCitacaoDoCampo()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        GrupoColetadoInput recusado = ComposicaoSemExibicao() with { Ordem = null, Subitens = [ItemDeTipoInvalido("COR_RACA")] };
        GrupoColetadoInput aceito = ComposicaoSemExibicao() with { Codigo = "COR_RACA", Ordem = 2 };
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), Comando(processo,
            [ItemComCitacao("PARENTESCO_MEMBRO_FAMILIA", "FILHO")], [recusado, aceito]));
        Recusas(resultado).Should().Equal(
            OrdemDoGrupoAusente, ("grupos[0].subitens[0].apresentacao.tipoDeCampo", ItemFormularioErrorCodes.TipoDeCampoInvalido),
            ("grupos[0].subitens[0].dadoCodigo", ItemFormularioErrorCodes.DadoNaoColetavel),
            (null, GrafoFormularioErrorCodes.DadoDuplicado),
            ("itens[0].regras.exibicao[0][0].dado", GrafoFormularioErrorCodes.CitaDadoDeMembroForaDoGrupo));
    }

    [Fact]
    public async Task Handle_GrupoSemCodigoComCampoCitado_NaoRecusaCitacao()
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        GrupoColetadoInput grupo = Composicao() with { Codigo = null!, Ordem = 2 };
        Result resultado = await HandleAsync(NovosMocks(processo, processo.Id), Comando(processo,
            [ItemComCitacao("PARENTESCO_MEMBRO_FAMILIA", "FILHO")], [grupo]));
        Recusas(resultado).Should().Equal(("grupos[0].codigo", GrupoFormularioErrorCodes.CodigoInvalido));
    }

    [Fact]
    public async Task Handle_ItemGrupoSecaoVinculoNovoECitacaoInvalidos_AcumulaNaOrdem()
    {
        ProcessoSeletivo processo = ProcessoComInscricao();
        Mocks mocks = NovosMocks(processo, processo.Id);
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com(
            [.. VocabularioSeed().Select(static d => d.Codigo == "OPCAO_LISTA_ESPERA" ? d with { Ativo = false } : d)]));
        DadoColetadoInput invalido = ItemDeTipoInvalido("PARENTESCO_MEMBRO_FAMILIA");
        DadoColetadoInput citacao = ItemCitandoDadoDesconhecido() with { PaginaCodigo = ConjuntoBasicoDaInscricao.CodigoDaSecao };
        DadoColetadoInput desativado = EntradaDoDadoColetadoDeTeste.Coletando("OPCAO_LISTA_ESPERA", 2).ComRotulo("Opção").DoTipo("ESCOLHA_UNICA").Construir();
        Result resultado = await DefinirNaInscricaoAsync(mocks, processo, [invalido, citacao, desativado], [GrupoSemOrdem()]);
        Recusas(resultado).Should().Equal(
            TipoDeCampoInvalido, ("itens[0].dadoCodigo", ItemFormularioErrorCodes.DadoNaoColetavel),
            OrdemDoGrupoAusente,
            ("itens[1].paginaCodigo", EstruturaFormularioErrorCodes.SecaoReservada),
            (null, VinculoCatalogoErrorCodes.DadoDesativado), (null, GrafoFormularioErrorCodes.DadoDuplicado),
            ("itens[1].regras.exibicao[0][0].dado", GrafoFormularioErrorCodes.CitaDadoNaoConhecido));
    }
}
