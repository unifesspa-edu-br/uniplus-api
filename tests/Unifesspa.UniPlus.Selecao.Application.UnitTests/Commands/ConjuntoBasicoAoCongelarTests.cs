namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ConjuntoBasicoAoCongelarTests
{
    [Fact(DisplayName = "O conjunto básico atualizado não altera as entidades, mesmo quando conferido novamente")]
    public void ConjuntoAtual_ConferidoDuasVezes_NaoAlteraAsEntidades()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out _);
        DadoColetado[] itens = [.. processo.DadosColetados];
        FormularioProcesso formulario = processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!;
        PaginaDoFormulario[] paginas = formulario.Paginas.ToArray();

        ConjuntoBasicoReconferido primeira = Conferir(processo, CatalogoDoConjuntoBasico.Dados);
        ConjuntoBasicoReconferido segunda = Conferir(processo, CatalogoDoConjuntoBasico.Dados);

        primeira.Conjunto.Should().BeNull();
        segunda.Conjunto.Should().BeNull();
        primeira.Recusas.Should().BeEmpty();
        segunda.Recusas.Should().BeEmpty();
        processo.DadosColetados.Should().Equal(itens, (atual, anterior) => ReferenceEquals(atual, anterior));
        formulario.Paginas.Should().Equal(paginas, (atual, anterior) => ReferenceEquals(atual, anterior));
    }

    [Fact(DisplayName = "O conjunto antigo recebe os itens atuais sem trocar o registro do item existente")]
    public void ConjuntoAntigo_RecebeItensAtuaisEPreservaRegistroExistente()
    {
        ProcessoSeletivo processo = ProcessoComConjuntoAntigo();
        DadoColetado existente = processo.DadosColetados.First();
        Guid id = existente.Id;
        ConjuntoBasicoReconferido conferido = Conferir(processo, CatalogoDoConjuntoBasico.Dados);

        conferido.Recusas.Should().BeEmpty();
        conferido.Conjunto.Should().NotBeNull();
        Aplicar(processo, conferido);
        processo.DadosColetados.First(i => i.DadoCodigo == existente.DadoCodigo).Should().BeSameAs(existente);
        existente.Id.Should().Be(id);
        existente.Rotulo.Should().Be(ConjuntoBasicoDaInscricao.Itens.First(i => i.DadoCodigo == existente.DadoCodigo).Apresentacao!.Rotulo);
        processo.DadosColetados.Select(i => i.DadoCodigo).Should().Contain("SEXO_CIVIL");
    }

    [Fact(DisplayName = "Um item básico existente que deixa de ser coletável não provoca recópia")]
    public void DadoExistenteNaoColetavel_NaoRecopiaOConjunto()
    {
        ProcessoSeletivo processo = ProcessoComConjuntoAntigo();
        DadoCandidatoView[] dados = CatalogoDoConjuntoBasico.Dados.Select(d => d.Codigo == "NOME" ? d with { Origem = CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado) } : d).ToArray();

        ConjuntoBasicoReconferido conferido = Conferir(processo, dados);

        conferido.Conjunto.Should().BeNull();
        conferido.Recusas.Should().BeEmpty();
    }

    private static void Aplicar(ProcessoSeletivo processo, ConjuntoBasicoReconferido conferido)
    {
        ProtecaoVigenteDasExigencias protecao = new(new Dictionary<string, ClassificacaoDeProtecao>(),
            new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid>());
        processo.RecopiarAoCongelar(new(new Dictionary<string, CopiaDoItemNoCatalogo>(), new HashSet<string>(),
            new Dictionary<Guid, UnidadeResponsavelSnapshot>(), protecao, MunicipiosConferidosNoGeo.Nenhum, new Dictionary<Guid, PadraoDeArquivoDoTipo>(), conferido.Conjunto))
            .IsSuccess.Should().BeTrue();
    }

    private static ProcessoSeletivo ProcessoComConjuntoAntigo()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo", out _);
        DadoColetado[] antigos = [.. FormularioDeTeste.DadosBasicosDeAntesDosDadosDeGenero()];
        processo.DefinirDadosColetados(PapelDoFormularioDeTeste.Inscricao, antigos).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static ConjuntoBasicoReconferido Conferir(ProcessoSeletivo processo, IReadOnlyList<DadoCandidatoView> dados) =>
        ReconferenciaDoConjuntoBasico.Reconferir(processo, ContextoDoCatalogo.De(processo, dados), null);
}
