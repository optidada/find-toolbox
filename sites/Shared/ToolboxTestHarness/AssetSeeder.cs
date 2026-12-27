using EPiServer;
using EPiServer.Core;
using EPiServer.DataAccess;
using EPiServer.Framework.Blobs;
using EPiServer.Security;
using EPiServer.ServiceLocation;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
#if NETFRAMEWORK
using TestBlock = AlloyCms11.Models.Blocks.EditorialBlock;
using TestMedia = AlloyCms11.Models.Media.GenericMedia;
#else
using TestBlock = AlloyCms12.Models.Blocks.EditorialBlock;
using TestMedia = AlloyCms12.Models.Media.GenericMedia;
#endif

namespace ToolboxTestHarness
{
    /// <summary>
    /// Blocks and a file for the edit UI search provider tests, in the assets folder "Toolbox test assets". The names start with a
    /// word that only one site uses, so the sites do not find each other's assets when they share an index.
    /// </summary>
    internal sealed class AssetSeeder
    {
        public const string FolderName = "Toolbox test assets";
        /// <summary>More than the 10 results the CMS asks for by default.</summary>
        public const int BlockCount = 12;
#if NETFRAMEWORK
        public const string Word = "Quartzfolder";
#else
        public const string Word = "Velvetanchor";
#endif

        private readonly IContentRepository _contentRepository;

        public AssetSeeder(IContentRepository contentRepository) => _contentRepository = contentRepository;

        /// <summary>Creates what is missing and returns everything, to be indexed.</summary>
        public List<IContent> Seed()
        {
            var folder = _contentRepository.GetChildren<ContentFolder>(ContentReference.GlobalBlockFolder).FirstOrDefault(f => f.Name == FolderName);
            if (folder == null)
            {
                folder = _contentRepository.GetDefault<ContentFolder>(ContentReference.GlobalBlockFolder);
                folder.Name = FolderName;
                folder = _contentRepository.Get<ContentFolder>(_contentRepository.Save(folder, SaveAction.Publish, AccessLevel.NoAccess));
            }

            var existing = _contentRepository.GetChildren<IContent>(folder.ContentLink).ToList();
            var assets = new List<IContent>();
            for (var i = 1; i <= BlockCount; i++)
            {
                var name = Word + " block " + i.ToString("00");
                assets.Add(existing.FirstOrDefault(c => c.Name == name) ?? CreateBlock(folder.ContentLink, name));
            }

            var fileName = Word + " file.txt";
            assets.Add(existing.FirstOrDefault(c => c.Name == fileName) ?? CreateFile(folder.ContentLink, fileName));

            var trashedName = Word + " trashed";
            var trashed = _contentRepository.GetChildren<IContent>(ContentReference.WasteBasket).FirstOrDefault(c => c.Name == trashedName);
            if (trashed == null)
            {
                var link = (existing.FirstOrDefault(c => c.Name == trashedName) ?? CreateBlock(folder.ContentLink, trashedName)).ContentLink.ToReferenceWithoutVersion();
                _contentRepository.Move(link, ContentReference.WasteBasket, AccessLevel.NoAccess, AccessLevel.NoAccess);
                trashed = _contentRepository.Get<IContent>(link);
            }

            assets.Add(trashed);
            return assets;
        }

        private IContent CreateBlock(ContentReference parent, string name)
        {
            var content = (IContent)_contentRepository.GetDefault<TestBlock>(parent);
            content.Name = name;
            return Publish(content);
        }

        private IContent CreateFile(ContentReference parent, string name)
        {
            var file = _contentRepository.GetDefault<TestMedia>(parent);
            file.Name = name;
            var blob = ServiceLocator.Current.GetInstance<IBlobFactory>().CreateBlob(file.BinaryDataContainer, ".txt");
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes("Toolbox test file")))
            {
                blob.Write(stream);
            }

            file.BinaryData = blob;
            return Publish(file);
        }

        private IContent Publish(IContent content)
            => _contentRepository.Get<IContent>(_contentRepository.Save(content, SaveAction.Publish, AccessLevel.NoAccess).ToReferenceWithoutVersion());
    }
}
