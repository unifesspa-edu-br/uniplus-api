namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;

using static CasosDeCitacaoDosFormularios;

public sealed class CitacoesNaGravacaoENaPublicacaoTests
{
    [Theory]
    [InlineData("AUSENTE")]
    [InlineData("DECLARADO")]
    [InlineData("DERIVADO")]
    [InlineData("INTEGRACAO")]
    public void Conferir_Pagina_MesmaRecusaNaGravacaoENaPublicacao(string dado)
    {
        FaseCronograma fase = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: true);
        ColetaDoFormulario coleta = (Coleta() with { Formulario = Coleta().Formulario with { FaseId = fase.Id }, Secoes = [new("PAGINA", 1, [dado])] }).ComAsRegrasDoGrafo();
        ConhecimentoDosDados conhecimento = Conhecimento(coleta) with { Cronograma = [fase] };
        PosicoesEnviadas posicoes = PosicoesEnviadas.DasPaginasEnviadas([.. ((string[])["PAGINA"]).Select(static (codigo, indice) => new OcorrenciaEnviada(codigo, indice, indice))], PaginasNaoMontadas.Nenhuma);
        FieldError gravacao = ConferenciaDasRegrasDosFormularios.DoFormulario(conhecimento, Formulario(), MomentoDaConferencia.GravacaoDoCabecalho).Single();
        FieldError publicacao = ConferenciaDasRegrasDosFormularios.Conferir(conhecimento).Single();
        gravacao.Error.Should().Be(publicacao.Error);
        publicacao.Field.Should().Be("formularios[0].paginas[0].exibicao[0][0].codigoDoDado");
    }

    [Theory]
    [InlineData("AUSENTE")]
    [InlineData("DECLARADO")]
    [InlineData("DERIVADO")]
    [InlineData("INTEGRACAO")]
    public void Conferir_Item_MesmaRecusaNaGravacaoENaPublicacao(string dado)
    {
        FaseCronograma fase = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: true);
        ColetaDoFormulario coleta = Coleta(Item("CAMPO", 1, dado)) with { Formulario = Coleta().Formulario with { FaseId = fase.Id } };
        ConhecimentoDosDados conhecimento = Conhecimento(coleta) with { Cronograma = [fase] };
        FieldError gravacao = ConferenciaDasRegrasDosFormularios.DoFormulario(conhecimento, Formulario(), MomentoDaConferencia.GravacaoDosItens).Single();
        FieldError publicacao = ConferenciaDasRegrasDosFormularios.Conferir(conhecimento).Single();

        gravacao.Error.Should().Be(publicacao.Error);
        publicacao.Field.Should().Be("formularios[0].itens[0].exibicao[0][0].codigoDoDado");
    }

    [Theory]
    [InlineData("AUSENTE")]
    [InlineData("DECLARADO")]
    [InlineData("DERIVADO")]
    [InlineData("INTEGRACAO")]
    public void Conferir_Grupo_MesmaRecusaNaGravacaoENaPublicacao(string dado)
    {
        FaseCronograma fase = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: true);
        GrupoDoGrafo grupo = new("GRUPO", 1, null, [dado], [Item("MEMBRO", 0)]);
        ColetaDoFormulario coleta = (Coleta() with { Formulario = Coleta().Formulario with { FaseId = fase.Id }, Grupos = [grupo] }).ComAsRegrasDoGrafo();
        ConhecimentoDosDados conhecimento = Conhecimento(coleta) with { Cronograma = [fase] };
        PosicoesEnviadas posicoes = PosicoesEnviadas.DasOcorrencias([], [new("GRUPO", 0, 0)], [[new("MEMBRO", 0, 0)]]);
        FieldError gravacao = ConferenciaDasRegrasDosFormularios.DoFormulario(conhecimento, Formulario(), MomentoDaConferencia.GravacaoDosItens).Single();
        FieldError publicacao = ConferenciaDasRegrasDosFormularios.Conferir(conhecimento).Single();

        gravacao.Error.Should().Be(publicacao.Error);
        publicacao.Field.Should().Be("formularios[0].grupos[0].exibicao[0][0].codigoDoDado");
    }

    [Theory]
    [InlineData("AUSENTE")]
    [InlineData("DECLARADO")]
    [InlineData("DERIVADO")]
    [InlineData("INTEGRACAO")]
    public void Conferir_Termo_MesmaRecusaNaGravacaoENaPublicacao(string dado)
    {
        FaseCronograma fase = FaseDeTeste.Criar(1, "INSCRICAO", coletaInscricao: true);
        ColetaDoFormulario coleta = (Coleta() with { Formulario = Coleta().Formulario with { FaseId = fase.Id }, Termos = [new("TERMO", [dado])] }).ComAsRegrasDoGrafo();
        ConhecimentoDosDados conhecimento = Conhecimento(coleta) with { Cronograma = [fase] };
        PosicoesEnviadas posicoes = PosicoesEnviadas.DosTermosEnviados([new TermoDeclarado("TERMO", 0, null, Obrigatoriedade.Sempre)]);
        FieldError gravacao = ConferenciaDasRegrasDosFormularios.DoFormulario(conhecimento, Formulario(), MomentoDaConferencia.GravacaoDosTermos).Single();
        FieldError publicacao = ConferenciaDasRegrasDosFormularios.Conferir(conhecimento).Single();
        gravacao.Error.Should().Be(publicacao.Error);
        publicacao.Field.Should().Be("formularios[0].termos[0].exibicao[0][0].codigoDoDado");
    }

}
