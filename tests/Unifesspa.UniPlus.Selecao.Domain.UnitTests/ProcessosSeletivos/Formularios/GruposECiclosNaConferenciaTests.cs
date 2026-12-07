namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class GruposECiclosNaConferenciaTests
{
    [Fact]
    public void Conferir_GrupoNaoEnviadoComCitacaoInvalidaAntiga_Aceita()
    {
        FormularioProcesso formulario = Formulario();
        GrupoColetado grupo = Grupo(formulario, "AUSENTE");
        ConfiguracaoDeclarada antes = Configuracao(formulario, [], [grupo]);
        GravacaoNoFormulario gravacao = GravacaoNoFormulario.DosItens(formulario, ApoioDaConferenciaDosFormularios.Posicoes());

        ConferenciaDaMudancaDosFormularios.Conferir(antes, new(), CatalogoDosDadosCitados.Vazio, gravacao).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_GrupoNaoEnviadoPerdeDadoCitado_RecusaComIdentificacao()
    {
        FormularioProcesso formulario = Formulario();
        DadoColetado origem = Item("ORIGEM", 0).Em(formulario);
        GrupoColetado grupo = Grupo(formulario, "ORIGEM");
        ConfiguracaoDeclarada antes = Configuracao(formulario, [origem], [grupo]);
        MudancaDaConfiguracao mudanca = new() { Campos = Troca.Retirando([origem]) };
        GravacaoNoFormulario gravacao = GravacaoNoFormulario.DosItens(formulario, ApoioDaConferenciaDosFormularios.Posicoes());

        FieldError recusa = ConferenciaDaMudancaDosFormularios.Conferir(antes, mudanca, CatalogoDosDadosCitados.Vazio, gravacao).Should().ContainSingle().Subject;
        recusa.Field.Should().BeNull();
        recusa.Error.Message.Should().Contain("ORIGEM").And.Contain("GRUPO").And.Contain("INSCRICAO");
    }

    [Fact]
    public void Conferir_CabecalhoCriaCicloPelaSecao_RecusaCiclo()
    {
        FormularioProcesso formulario = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Habilitacao);
        PaginaDoFormulario pagina = PaginaDoFormulario.Criar(new PaginaEstrutura("DADOS", 0, TipoPaginaFormulario.Secao, null),
            "Dados", null, null, ExibicaoDeTeste.Quando("A", Operador.Igual, true)).Value!;
        FormularioProcesso novo = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Habilitacao,
            [pagina, FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao)[1]]);
        DadoColetado item = DadoColetadoDeTeste.Coletando("A", 0).NaSecao("DADOS").Construir().Em(formulario);
        ConfiguracaoDeclarada antes = Configuracao(formulario, [item], []);
        GravacaoNoFormulario gravacao = GravacaoNoFormulario.DoCabecalho(formulario, novo, PosicoesEnviadas.Nenhuma);

        ConferenciaDaMudancaDosFormularios.Conferir(antes, new(), CatalogoDosDadosCitados.Vazio, gravacao)
            .Should().Contain(erro => erro.Error.Code == GrafoFormularioErrorCodes.GrafoComCiclo && erro.Field == null);
    }

    [Fact]
    public void Conferir_CabecalhoComCicloAntigo_NaoRepeteRecusaDoCiclo()
    {
        FormularioProcesso formulario = Formulario();
        DadoColetado a = Item("A", 0, "B").Em(formulario);
        DadoColetado b = Item("B", 1, "A").Em(formulario);
        ConfiguracaoDeclarada antes = Configuracao(formulario, [a, b], []);
        GravacaoNoFormulario gravacao = GravacaoNoFormulario.DoCabecalho(formulario, formulario, PosicoesEnviadas.Nenhuma);

        ConferenciaDaMudancaDosFormularios.Conferir(antes, new(), CatalogoDosDadosCitados.Vazio, gravacao)
            .Should().NotContain(erro => erro.Error.Code == GrafoFormularioErrorCodes.GrafoComCiclo);
    }

    private static FormularioProcesso Formulario() => LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Inscricao);

    private static DadoColetado Item(string codigo, int ordem, string? citado = null) => DadoColetadoDeTeste.Coletando(codigo, ordem)
        .ExibidoQuando(citado is null ? null : ExibicaoDeTeste.Quando(citado, Operador.Igual, true)).Construir();

    private static GrupoColetado Grupo(FormularioProcesso formulario, string dado)
    {
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("GRUPO", 1)
            .ExibidoQuando(ExibicaoDeTeste.Quando(dado, Operador.Igual, true)).ComCampos(Item("MEMBRO", 0)).Construir();
        grupo.VincularFormulario(formulario);
        return grupo;
    }

    private static ConfiguracaoDeclarada Configuracao(FormularioProcesso formulario, DadoColetado[] itens, GrupoColetado[] grupos) =>
        ApoioDaConferenciaDosFormularios.Configuracao(new(itens, grupos, [formulario], [], [], [], null));
}
