namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Arquivos de anexo com cursos e pessoas fictícios.</summary>
internal static class ArquivosDeAnexoDeTeste
{
    internal const string Fisica = "Física (Licenciatura) — Faculdade de Física — Marabá — Noturno";
    internal const string Quimica = "Química (Licenciatura) — Faculdade de Química — Marabá — Noturno";

    internal static readonly IdentificacaoPublica Fernanda = new("00000102", "Fernanda Laura Nicole Drumond");

    internal const string FimDoTitulo = " – Resultado da classificação (preliminar) – Processo Seletivo Regular - PSR/2027";

    internal static readonly ResultadoNoDocumento Preliminar = new(
        "Processo Seletivo Regular - PSR/2027", IdentificadorLegivel.Criar("psr-2027-edital-50").Value!, "Resultado da classificação", PapelDaPublicacaoPrevista.Preliminar,
        ConfiguracaoPublicadaDeTeste.Localidade);

    internal static readonly AssinantesDoDocumento Assinantes = new("Marabá/PA, 28 de janeiro de 2027", ["Betina Fictícia", "Breno Fictício"]);

    internal static LinhaDaClassificacao Classificada { get; } = new(
        Fernanda, 1, 700m, new("LI_EP — Escola pública", "AC — Ampla concorrência"), SituacaoNoDocumento.ClassificadaEmVaga, Eliminacao: null);

    internal static LinhaDaListaDeEspera NaListaDeEspera { get; } = new(Fernanda, "AC — Ampla concorrência", 3);

    internal static LinhaDaClassificacao Eliminada(ExplicacaoDaEliminacao explicacao) =>
        new(Fernanda, Posicao: null, NotaFinal: null, Vaga: null, SituacaoNoDocumento.Eliminada, explicacao);

    internal static ParteDoCurso<TLinha> Parte<TLinha>(string curso, params TLinha[] linhas) => new(
        new(Guid.CreateVersion7(), CopiaDaOfertaDeCurso.Criar("OFERTA", curso, "Licenciatura", $"Faculdade de {curso}", "Marabá", "REGULAR", ["NOTURNO"]).Value!, linhas), 1, 1);

    internal static ArquivoDoAnexo<TLinha> Arquivo<TLinha>(params ParteDoCurso<TLinha>[] partes) => new(1, 1, partes);
}
