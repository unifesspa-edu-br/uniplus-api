namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class CicloDaHomologacaoDasInscricoes
{
    internal static Veredicto Conferir(CronogramaDoProcesso cronograma)
    {
        CicloDaFase[] fases = [.. cronograma.Fases.Select(CicloDaFase.De)
            .Where(static ciclo => ExigenciaDaHomologacaoPorOrigem.HomologaAsInscricoes(ciclo.Fase))];
        CicloDaFase[] avaliadas = [.. fases.Where(static ciclo => ciclo.Estado == EstadoDoCiclo.Avaliada)];
        FieldError[] causas = [.. avaliadas.Where(SemPreliminar).Select(RecusaDoPreliminar),
            .. avaliadas.Where(static ciclo => !ciclo.Fase.Atos.AdmiteRecurso).Select(RecusaDoRecurso),
            .. avaliadas.Where(RecursoDeOutroResultado).Select(RecusaDoResultado)];
        FaseOuEtapaCitada[] recusadas = [.. ExigenciaDaHomologacaoPorOrigem.FasesRecusadasQueImpedemConhecerHomologacao(cronograma),
            .. fases.Where(static ciclo => ciclo.Estado != EstadoDoCiclo.Avaliada).Select(static ciclo => ciclo.Fase.Citada)];
        return new Veredicto(causas, recusadas, false);
    }

    private static bool SemPreliminar(CicloDaFase ciclo) => !ciclo.Fase.Atos.Produtos.Any(p =>
        p.AtoCodigo == ciclo.Resultado && p.Papel == PapelDaPublicacaoPrevista.Preliminar);

    private static bool RecursoDeOutroResultado(CicloDaFase ciclo) => ciclo.Fase.Atos.AdmiteRecurso
        && ciclo.Fase.Atos.AtoDaAncoraDoRecurso is { } resultado && resultado != ciclo.Resultado;

    private static FieldError RecusaDoPreliminar(CicloDaFase ciclo) => CronogramaDoProcesso.NaFase(
        ciclo.Posicao, FaseDeclarada.ListaDosProdutos, new DomainError(
            HomologacaoDasInscricoesErrorCodes.ResultadoPreliminarAusente,
            $"A fase {ciclo.Fase.Citacao} homologa as inscrições e precisa publicar o resultado preliminar do ato '{ciclo.Resultado}'."));

    private static FieldError RecusaDoRecurso(CicloDaFase ciclo) => CronogramaDoProcesso.NaFase(
        ciclo.Posicao, FaseDeclarada.CampoDaRegraDeRecurso, new DomainError(
            HomologacaoDasInscricoesErrorCodes.RegraDeRecursoAusente,
            $"A fase {ciclo.Fase.Citacao} homologa as inscrições e precisa de regra de recurso que comece no resultado preliminar."));

    private static FieldError RecusaDoResultado(CicloDaFase ciclo) => CronogramaDoProcesso.NaFase(
        ciclo.Posicao, "regraRecurso.atoAncoraCodigo", new DomainError(
            HomologacaoDasInscricoesErrorCodes.RecursoDeOutroResultado,
            $"A regra de recurso da fase {ciclo.Fase.Citacao} precisa começar no resultado preliminar da homologação das inscrições, e não em outro resultado."));

    private enum EstadoDoCiclo { Avaliada, JaRecusada, Indeterminado }

    private readonly record struct CicloDaFase(FaseDeclarada Fase, int Posicao, EstadoDoCiclo Estado)
    {
        internal string Resultado => Fase.Atos.RegraDeHomologacao!.ResultadoAtoCodigo!;

        internal static CicloDaFase De(FaseDeclarada fase, int posicao) => new(fase, posicao, EstadoDe(fase));

        private static EstadoDoCiclo EstadoDe(FaseDeclarada fase)
        {
            if (fase.Atos.RegraDeHomologacao?.ResultadoAtoCodigo is not { } resultado || !fase.Atos.PublicaComPapel(resultado))
            {
                return EstadoDoCiclo.JaRecusada;
            }

            if (fase.ParteRecusadaEm(FaseDeclarada.CampoDaRegraDeRecurso))
            {
                return EstadoDoCiclo.Indeterminado;
            }

            return fase.Atos.AtoDaAncoraDoRecurso != resultado || !fase.Atos.TiposFechadosNaPropriaFase().Contains(resultado)
                ? EstadoDosProdutos(fase) : EstadoDoCiclo.Avaliada;
        }

        private static EstadoDoCiclo EstadoDosProdutos(FaseDeclarada fase) =>
            fase.ParteRecusadaEm(FaseDeclarada.ListaDosProdutos) ? EstadoDoCiclo.Indeterminado : EstadoDoCiclo.Avaliada;
    }
}
