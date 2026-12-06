namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConteudoDoFormularioTests
{
    [Fact]
    public void ComOConteudoDe_OutroFormulario_PreservaIdentidadeEOrigem()
    {
        FormularioProcesso dono = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Habilitacao);
        FormularioProcesso outro = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.IsencaoTaxa, Guid.NewGuid());

        FormularioProcesso copia = dono.ComOConteudoDe(outro);

        copia.Id.Should().Be(dono.Id);
        copia.Codigo.Should().Be(dono.Codigo);
        copia.ProcessoSeletivoId.Should().Be(dono.ProcessoSeletivoId);
        copia.ModeloDeOrigem.Should().Be(dono.ModeloDeOrigem);
        copia.FaseId.Should().Be(outro.FaseId);
        copia.Obrigatorio.Should().Be(outro.Obrigatorio);
    }

    [Fact]
    public void ComOConteudoDe_PaginasDoOutro_CopiaSemAlterarOsFormularios()
    {
        FormularioProcesso dono = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Inscricao);
        FormularioProcesso outro = LigacaoAoFormulario.FormularioNoPapel(PapelDoFormularioDeTeste.Habilitacao);
        PaginaDoFormulario pagina = outro.Paginas[0];
        int quantidadeAnterior = dono.Paginas.Count;

        FormularioProcesso copia = dono.ComOConteudoDe(outro);

        dono.Paginas.Should().HaveCount(quantidadeAnterior);
        pagina.FormularioProcessoId.Should().Be(outro.Id);
        copia.Paginas[0].Should().NotBeSameAs(pagina);
        copia.Paginas[0].FormularioProcessoId.Should().Be(dono.Id);
        copia.Paginas.Select(p => p.Codigo).Should().Equal(outro.Paginas.Select(p => p.Codigo));
    }
}
